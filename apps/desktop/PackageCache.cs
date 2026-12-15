using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace WallpaperManager.Desktop
{
    public sealed class PackageCacheResult
    {
        public string RootPath { get; set; }
        public string ResourceBaseUrl { get; set; }
        public string Entry { get; set; }
    }

    public static class PackageCache
    {
        public static readonly string DirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperManager", "cache", "packages");

        public static async Task<PackageCacheResult> GetAsync(ApiClient api, string server, PreviewDescriptor descriptor,
            string userName, string password, string sessionCookie, IProgress<double> progress, CancellationToken cancellation)
        {
            string finalPath = Path.Combine(DirectoryPath, descriptor.workshopId);
            string marker = Path.Combine(finalPath, ".complete");
            if (File.Exists(marker) && File.ReadAllText(marker) == descriptor.entry)
                return new PackageCacheResult { RootPath = finalPath, ResourceBaseUrl = ResourceBase(descriptor.workshopId), Entry = descriptor.entry };
            ResourceManifest manifest = await api.GetResourceManifestAsync(server, descriptor.workshopId, userName, password);
            if (manifest.files == null || manifest.files.Length == 0) throw new InvalidOperationException("壁纸资源清单为空，无法完整缓存。");
            string staging = finalPath + ".download";
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            string resources = Path.Combine(staging, "api", "wallpapers", descriptor.workshopId, "resources");
            Directory.CreateDirectory(resources);
            long total = 0;
            foreach (ResourceFile file in manifest.files) total += file.size;
            long downloaded = 0;
            using (var http = new HttpClient(new HttpClientHandler { UseCookies = false }))
            {
                http.Timeout = Timeout.InfiniteTimeSpan;
                http.DefaultRequestHeaders.UserAgent.ParseAdd("WallpaperManagerDesktop/1.0");
                try
                {
                    foreach (ResourceFile file in manifest.files)
                    {
                        string relative = ValidateRelative(file.path);
                        string url = NormalizeServer(server) + "/api/wallpapers/" + descriptor.workshopId + "/resources/" + EscapePath(relative);
                        using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                        {
                            ApiClient.AddBasicAuthentication(request, userName, password);
                            if (!string.IsNullOrWhiteSpace(sessionCookie)) request.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
                            using (HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation))
                            {
                                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                                    throw new AuthenticationRequiredException("会话已失效，请重新验证。");
                                response.EnsureSuccessStatusCode();
                                string destination = Path.Combine(resources, relative.Replace('/', Path.DirectorySeparatorChar));
                                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                                using (Stream input = await response.Content.ReadAsStreamAsync())
                                using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 262144, FileOptions.Asynchronous | FileOptions.SequentialScan))
                                {
                                    var buffer = new byte[262144];
                                    while (true)
                                    {
                                        int read = await input.ReadAsync(buffer, 0, buffer.Length, cancellation);
                                        if (read == 0) break;
                                        await output.WriteAsync(buffer, 0, read, cancellation);
                                        downloaded += read;
                                        progress.Report(total > 0 ? (double)downloaded / total : -1);
                                    }
                                    await output.FlushAsync(cancellation);
                                }
                            }
                        }
                    }
                    if (Directory.Exists(finalPath)) Directory.Delete(finalPath, true);
                    Directory.Move(staging, finalPath);
                    File.WriteAllText(marker, descriptor.entry);
                    progress.Report(1);
                    return new PackageCacheResult { RootPath = finalPath, ResourceBaseUrl = ResourceBase(descriptor.workshopId), Entry = descriptor.entry };
                }
                catch
                {
                    if (Directory.Exists(staging)) Directory.Delete(staging, true);
                    throw;
                }
            }
        }

        private static string ResourceBase(string workshopId)
        {
            return "https://wallpaper.local/api/wallpapers/" + workshopId + "/resources";
        }

        private static string NormalizeServer(string server)
        {
            return ApiClient.NormalizeServer(server);
        }

        private static string EscapePath(string relative)
        {
            return string.Join("/", Array.ConvertAll(relative.Split('/'), Uri.EscapeDataString));
        }

        private static string ValidateRelative(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("/") || value.Contains("\\") || value.Contains(":"))
                throw new InvalidOperationException("资源清单包含不安全路径。");
            string[] parts = value.Split('/');
            foreach (string part in parts)
                if (string.IsNullOrWhiteSpace(part) || part == "." || part == "..")
                    throw new InvalidOperationException("资源清单包含不安全路径。");
            return value;
        }
    }
}
