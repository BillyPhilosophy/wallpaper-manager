using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WallpaperManager.Desktop
{
    public sealed class AuthenticatedMediaProxy : IDisposable
    {
        private readonly Uri target;
        private readonly string userName;
        private readonly string password;
        private readonly string sessionCookie;
        private readonly HttpClient http;
        private readonly CancellationTokenSource stopping = new CancellationTokenSource();
        private TcpListener listener;

        public event Action<string> Failed;

        private static readonly object LogLock = new object();
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperManager", "desktop-media.log");

        public AuthenticatedMediaProxy(Uri target, string userName, string password, string sessionCookie)
        {
            this.target = target;
            this.userName = userName;
            this.password = password;
            this.sessionCookie = sessionCookie;
            http = new HttpClient(new HttpClientHandler { UseCookies = false });
            http.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WallpaperManagerDesktop/1.0");
        }

        public Uri Start()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task acceptTask = AcceptClientsAsync();
            string extension = Path.GetExtension(target.LocalPath);
            return new Uri("http://127.0.0.1:" + port + "/video" + extension, UriKind.Absolute);
        }

        private async Task AcceptClientsAsync()
        {
            try
            {
                while (!stopping.IsCancellationRequested)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    Task clientTask = HandleClientAsync(client);
                }
            }
            catch { }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (NetworkStream output = client.GetStream())
                {
                    string requestText = await ReadHeadersAsync(output);
                    string[] lines = requestText.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length == 0) return;
                    string[] requestLine = lines[0].Split(' ');
                    if (requestLine.Length < 2) return;
                    var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int colon = lines[i].IndexOf(':');
                        if (colon > 0) headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
                    }
                    using (var request = new HttpRequestMessage(HttpMethod.Get, target))
                    {
                        CopyRequestHeader(request, headers, "Range");
                        CopyRequestHeader(request, headers, "If-Range");
                        CopyRequestHeader(request, headers, "If-None-Match");
                        CopyRequestHeader(request, headers, "If-Modified-Since");
                        CopyRequestHeader(request, headers, "Accept");
                        ApiClient.AddBasicAuthentication(request, userName, password);
                        if (!string.IsNullOrWhiteSpace(sessionCookie)) request.Headers.TryAddWithoutValidation("Cookie", sessionCookie);
                        using (HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stopping.Token))
                        {
                            string contentType = response.Content.Headers.ContentType == null ? "未知" : response.Content.Headers.ContentType.ToString();
                            Log("上游响应 " + (int)response.StatusCode + " · " + contentType + " · " + target.AbsoluteUri);
                            if (!response.IsSuccessStatusCode)
                                Report("视频源返回 " + (int)response.StatusCode + "，Content-Type=" + contentType);
                            await WriteResponseHeadersAsync(output, response);
                            if (requestLine[0] != "HEAD")
                            {
                                using (Stream input = await response.Content.ReadAsStreamAsync())
                                    await CopyContentAsync(input, output, stopping.Token);
                            }
                        }
                    }
                }
            }
            catch (Exception error)
            {
                if (stopping.IsCancellationRequested) return;
                if (error is IOException || error is SocketException)
                {
                    Log("连接已结束：" + error.Message + " · " + target.AbsoluteUri);
                    return;
                }
                Report("视频源请求失败：" + error.GetType().Name + "：" + error.Message);
            }
        }

        private static async Task<string> ReadHeadersAsync(NetworkStream stream)
        {
            var bytes = new MemoryStream();
            var buffer = new byte[1];
            while (bytes.Length < 32768)
            {
                int read = await stream.ReadAsync(buffer, 0, 1);
                if (read == 0) break;
                bytes.WriteByte(buffer[0]);
                int length = (int)bytes.Length;
                if (length >= 4 && buffer[0] == 10)
                {
                    byte[] data = bytes.GetBuffer();
                    if (data[length - 4] == 13 && data[length - 3] == 10 && data[length - 2] == 13)
                        break;
                }
            }
            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        private static void CopyRequestHeader(HttpRequestMessage request, Dictionary<string, string> headers, string name)
        {
            string value;
            if (headers.TryGetValue(name, out value)) request.Headers.TryAddWithoutValidation(name, value);
        }

        private static async Task WriteResponseHeadersAsync(NetworkStream output, HttpResponseMessage response)
        {
            var headers = new StringBuilder();
            headers.Append("HTTP/1.1 ").Append((int)response.StatusCode).Append(' ').Append(response.ReasonPhrase ?? "OK").Append("\r\n");
            AppendHeader(headers, "Content-Type", response.Content.Headers.ContentType == null ? null : response.Content.Headers.ContentType.ToString());
            AppendHeader(headers, "Content-Length", response.Content.Headers.ContentLength == null ? null : response.Content.Headers.ContentLength.Value.ToString(CultureInfo.InvariantCulture));
            AppendHeader(headers, "Content-Range", response.Content.Headers.ContentRange == null ? null : response.Content.Headers.ContentRange.ToString());
            AppendHeader(headers, "Accept-Ranges", response.Headers.AcceptRanges == null ? null : string.Join(", ", response.Headers.AcceptRanges));
            AppendHeader(headers, "ETag", response.Headers.ETag == null ? null : response.Headers.ETag.ToString());
            AppendHeader(headers, "Last-Modified", response.Content.Headers.LastModified == null ? null : response.Content.Headers.LastModified.Value.ToString("R", CultureInfo.InvariantCulture));
            AppendHeader(headers, "Cache-Control", response.Headers.CacheControl == null ? null : response.Headers.CacheControl.ToString());
            headers.Append("Connection: close\r\n\r\n");
            byte[] data = Encoding.ASCII.GetBytes(headers.ToString());
            await output.WriteAsync(data, 0, data.Length);
        }

        private static void AppendHeader(StringBuilder headers, string name, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) headers.Append(name).Append(": ").Append(value).Append("\r\n");
        }

        private static async Task CopyContentAsync(Stream input, NetworkStream output, CancellationToken cancellation)
        {
            var buffer = new byte[65536];
            while (true)
            {
                int read = await input.ReadAsync(buffer, 0, buffer.Length, cancellation);
                if (read == 0) break;
                await output.WriteAsync(buffer, 0, read, cancellation);
            }
        }

        private void Report(string message)
        {
            Log(message + " · " + target.AbsoluteUri);
            if (Failed != null) Failed(message);
        }

        private static void Log(string message)
        {
            try
            {
                lock (LogLock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                    File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            stopping.Cancel();
            if (listener != null) listener.Stop();
            http.Dispose();
            stopping.Dispose();
        }
    }
}
