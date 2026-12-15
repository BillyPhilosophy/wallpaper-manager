using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;

namespace WallpaperManager.Desktop
{
    [DataContract]
    public sealed class WallpaperItem
    {
        [DataMember] public string workshopId { get; set; }
        [DataMember] public string title { get; set; }
        [DataMember] public string type { get; set; }
        [DataMember] public string contentRating { get; set; }

        public override string ToString() { return title; }
    }

    [DataContract]
    public sealed class WallpaperPage
    {
        [DataMember] public WallpaperItem[] items;
        [DataMember] public int page;
        [DataMember] public int pageSize;
        [DataMember] public int total;
    }

    [DataContract]
    public sealed class PreviewDescriptor
    {
        [DataMember] public string workshopId;
        [DataMember] public string mode;
        [DataMember] public string type;
        [DataMember] public string resourceBaseUrl;
        [DataMember] public string entry;
        [DataMember] public string message;
    }

    [DataContract]
    public sealed class ResourceManifest
    {
        [DataMember] public string workshopId;
        [DataMember] public ResourceFile[] files;
    }

    [DataContract]
    public sealed class ResourceFile
    {
        [DataMember] public string path;
        [DataMember] public long size;
    }

    [DataContract]
    public sealed class AuthMessage
    {
        [DataMember] public string message;
    }

    [DataContract]
    public sealed class DesktopSettings
    {
        [DataMember] public string ServerUrl = "http://192.168.1.100:8083";
        [DataMember] public string UserName = string.Empty;
        [DataMember] public double Volume = 0.5;
        [DataMember] public bool Muted = true;
        [DataMember] public bool FillScreen = true;
        [DataMember] public bool RatingEveryone = true;
        [DataMember] public bool RatingPg13 = true;
        [DataMember] public bool RatingMature = false;
        [DataMember] public bool RatingUnrated = false;

        [OnDeserializing]
        private void SetDefaults(StreamingContext context)
        {
            RatingEveryone = true;
            RatingPg13 = true;
            RatingMature = false;
            RatingUnrated = false;
        }
    }

    public static class SettingsStore
    {
        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperManager", "desktop-settings.json");

        public static DesktopSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new DesktopSettings();
                using (FileStream stream = File.OpenRead(FilePath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(DesktopSettings));
                    return (DesktopSettings)serializer.ReadObject(stream) ?? new DesktopSettings();
                }
            }
            catch { return new DesktopSettings(); }
        }

        public static void Save(DesktopSettings settings)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (FileStream stream = File.Create(FilePath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(DesktopSettings));
                    serializer.WriteObject(stream, settings);
                }
            }
            catch { }
        }
    }

    public sealed class AuthenticationRequiredException : Exception
    {
        public AuthenticationRequiredException(string message) : base(message) { }
    }

    public sealed class ApiClient
    {
        private readonly CookieContainer cookies = new CookieContainer();
        private readonly HttpClient http;

        public ApiClient()
        {
            http = new HttpClient(new HttpClientHandler { CookieContainer = cookies });
            http.Timeout = TimeSpan.FromSeconds(140);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("WallpaperManagerDesktop/1.0");
        }

        public static string NormalizeServer(string value)
        {
            Uri uri;
            if (!Uri.TryCreate((value ?? string.Empty).Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || string.IsNullOrWhiteSpace(uri.Host))
                throw new ArgumentException("请输入有效的设备地址，例如 https://paper.example.com 或 http://192.168.1.100:8083");
            return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        }

        public static void AddBasicAuthentication(HttpRequestMessage request, string userName, string password)
        {
            if (string.IsNullOrWhiteSpace(userName)) return;
            string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(userName + ":" + (password ?? string.Empty)));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        }

        public async Task LoginAsync(string server, string code, string userName, string password)
        {
            code = (code ?? string.Empty).Trim();
            if (code.Length != 6) throw new ArgumentException("请输入 Authenticator 当前显示的 6 位动态验证码。");
            foreach (char value in code) if (!char.IsDigit(value)) throw new ArgumentException("动态验证码必须是 6 位数字。");
            using (var request = new HttpRequestMessage(HttpMethod.Post, NormalizeServer(server) + "/api/auth/login"))
            {
                AddBasicAuthentication(request, userName, password);
                request.Content = new StringContent("{\"code\":\"" + code + "\"}", Encoding.UTF8, "application/json");
                using (HttpResponseMessage response = await http.SendAsync(request))
                {
                    string body = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException("动态验证码校验失败：" + ReadMessage(body));
                }
            }
        }

        public string GetCookieHeader(string server)
        {
            return cookies.GetCookieHeader(new Uri(NormalizeServer(server)));
        }

        public Task<WallpaperPage> GetVideosAsync(string server, string query)
        {
            return GetVideosAsync(server, query, string.Empty, string.Empty);
        }

        public async Task<WallpaperPage> GetVideosAsync(string server, string query, string userName, string password)
        {
            string url = NormalizeServer(server) + "/api/wallpapers?status=downloaded&type=video,scene,web&page=1&pageSize=100";
            if (!string.IsNullOrWhiteSpace(query)) url += "&q=" + Uri.EscapeDataString(query.Trim());
            return await GetJsonAsync<WallpaperPage>(url, userName, password);
        }

        public async Task<PreviewDescriptor> GetDescriptorAsync(string server, string workshopId, string userName, string password)
        {
            return await GetJsonAsync<PreviewDescriptor>(NormalizeServer(server) + "/api/wallpapers/" +
                Uri.EscapeDataString(workshopId) + "/preview-descriptor", userName, password);
        }

        public async Task<ResourceManifest> GetResourceManifestAsync(string server, string workshopId, string userName, string password)
        {
            return await GetJsonAsync<ResourceManifest>(NormalizeServer(server) + "/api/wallpapers/" +
                Uri.EscapeDataString(workshopId) + "/resources-index", userName, password);
        }

        public Task<Uri> GetVideoUriAsync(string server, string workshopId)
        {
            return GetVideoUriAsync(server, workshopId, string.Empty, string.Empty);
        }

        public async Task<Uri> GetVideoUriAsync(string server, string workshopId, string userName, string password)
        {
            string authority = NormalizeServer(server);
            var descriptor = await GetJsonAsync<PreviewDescriptor>(authority + "/api/wallpapers/" +
                Uri.EscapeDataString(workshopId) + "/preview-descriptor", userName, password);
            if (descriptor.mode != "local-video" || string.IsNullOrWhiteSpace(descriptor.entry) ||
                string.IsNullOrWhiteSpace(descriptor.resourceBaseUrl))
                throw new InvalidOperationException(descriptor.message ?? "这张壁纸没有可播放的本地视频");
            var path = new StringBuilder(descriptor.resourceBaseUrl.TrimEnd('/'));
            foreach (string segment in descriptor.entry.Split('/'))
                path.Append('/').Append(Uri.EscapeDataString(segment));
            return new Uri(authority + path, UriKind.Absolute);
        }

        private async Task<T> GetJsonAsync<T>(string url, string userName, string password)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                AddBasicAuthentication(request, userName, password);
                using (HttpResponseMessage response = await http.SendAsync(request))
                {
                    string body = await response.Content.ReadAsStringAsync();
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                        throw new AuthenticationRequiredException("服务器要求认证，请检查 Basic Auth，或输入有效的 6 位动态验证码。");
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        throw new InvalidOperationException("接口返回 404。当前域名的 API 可能需要使用 HTTPS，或反向代理未转发 /api。");
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException("设备返回 " + (int)response.StatusCode + "：" + Truncate(body));
                    using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(body)))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(T));
                        return (T)serializer.ReadObject(stream);
                    }
                }
            }
        }

        private static string ReadMessage(string body)
        {
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(body ?? string.Empty)))
                {
                    var serializer = new DataContractJsonSerializer(typeof(AuthMessage));
                    var result = (AuthMessage)serializer.ReadObject(stream);
                    if (!string.IsNullOrWhiteSpace(result.message)) return result.message;
                }
            }
            catch { }
            return "验证码无效或已过期，请重新输入。";
        }

        private static string Truncate(string value)
        {
            string text = (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
            return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
        }
    }
}
