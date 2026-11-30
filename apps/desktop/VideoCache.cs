using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace WallpaperManager.Desktop
{
    public static class VideoCache
    {
        public static readonly string DirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperManager", "cache");

        public static async Task<Uri> GetFileAsync(Uri source, string workshopId, string userName, string password, string sessionCookie,
            IProgress<double> progress, CancellationToken cancellation)
        {
            string extension = Path.GetExtension(source.LocalPath);
            if (string.IsNullOrWhiteSpace(extension) || extension.Length > 8) extension = ".mp4";
            string safeId = string.Empty;
            foreach (char value in workshopId ?? string.Empty)
                if (char.IsLetterOrDigit(value) || value == '-' || value == '_') safeId += value;
            if (string.IsNullOrWhiteSpace(safeId)) safeId = "wallpaper";
            Directory.CreateDirectory(DirectoryPath);
            string finalPath = Path.Combine(DirectoryPath, safeId + extension);
            if (File.Exists(finalPath) && new FileInfo(finalPath).Length > 0)
            {
                progress.Report(1);
                return new Uri(finalPath, UriKind.Absolute);
            }
            string temporaryPath = finalPath + ".download";
            using (var http = new HttpClient(new HttpClientHandler { UseCookies = false }))
            {
                http.Timeout = Timeout.InfiniteTimeSpan;
                http.DefaultRequestHeaders.UserAgent.ParseAdd("WallpaperManagerDesktop/1.0");
                using (var request = new HttpRequestMessage(HttpMethod.Get, source))
                {
                    ApiClient.AddBasicAuthentication(request, userName, password);
                    if (!string.IsNullOrWhiteSpace(sessionCookie)) request.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
                    using (HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation))
                    {
                        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                            throw new AuthenticationRequiredException("会话已失效，请重新验证。");
                        response.EnsureSuccessStatusCode();
                        long? total = response.Content.Headers.ContentLength;
                        try
                        {
                            using (Stream input = await response.Content.ReadAsStreamAsync())
                            using (var output = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144, FileOptions.Asynchronous | FileOptions.SequentialScan))
                            {
                                var buffer = new byte[262144];
                                long downloaded = 0;
                                while (true)
                                {
                                    int read = await input.ReadAsync(buffer, 0, buffer.Length, cancellation);
                                    if (read == 0) break;
                                    await output.WriteAsync(buffer, 0, read, cancellation);
                                    downloaded += read;
                                    progress.Report(total.HasValue && total.Value > 0 ? (double)downloaded / total.Value : -1);
                                }
                                await output.FlushAsync(cancellation);
                            }
                            if (File.Exists(finalPath)) File.Delete(finalPath);
                            File.Move(temporaryPath, finalPath);
                            progress.Report(1);
                            return new Uri(finalPath, UriKind.Absolute);
                        }
                        catch
                        {
                            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
                            throw;
                        }
                    }
                }
            }
        }
    }
}
