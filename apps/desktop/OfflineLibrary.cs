using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace WallpaperManager.Desktop
{
    /// <summary>
    /// 离线模式下只读取本机缓存：完整的 Scene/Web 包，以及已下载的本地视频。
    /// 不访问任何网络接口。
    /// </summary>
    public static class OfflineLibrary
    {
        private static readonly string MetadataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WallpaperManager", "offline-library.json");

        [DataContract]
        private sealed class ProjectMetadata
        {
            [DataMember(Name = "title")] public string Title { get; set; }
            [DataMember(Name = "type")] public string Type { get; set; }
            [DataMember(Name = "contentrating")] public string ContentRating { get; set; }
        }

        public static WallpaperPage LoadPage()
        {
            var remembered = LoadRemembered();
            var items = new List<WallpaperItem>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (Directory.Exists(PackageCache.DirectoryPath))
            {
                foreach (string directory in Directory.GetDirectories(PackageCache.DirectoryPath))
                {
                    string id = Path.GetFileName(directory);
                    if (string.IsNullOrWhiteSpace(id) || id.EndsWith(".download", StringComparison.OrdinalIgnoreCase)) continue;
                    WallpaperItem item = ReadPackage(directory, id);
                    if (item == null) continue;
                    ApplyRemembered(item, remembered);
                    if (seen.Add(item.workshopId)) items.Add(item);
                }
            }

            if (Directory.Exists(VideoCache.DirectoryPath))
            {
                foreach (string file in Directory.GetFiles(VideoCache.DirectoryPath))
                {
                    if (!IsVideoCacheFile(file)) continue;
                    string id = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(id) || seen.Contains(id)) continue;
                    var item = new WallpaperItem
                    {
                        workshopId = id,
                        title = "本地视频 " + id,
                        type = "video",
                        contentRating = "unrated"
                    };
                    ApplyRemembered(item, remembered);
                    if (string.IsNullOrWhiteSpace(item.title)) item.title = "本地视频 " + id;
                    if (string.IsNullOrWhiteSpace(item.type)) item.type = "video";
                    if (string.IsNullOrWhiteSpace(item.contentRating)) item.contentRating = "unrated";
                    if (seen.Add(id)) items.Add(item);
                }
            }

            items.Sort(delegate(WallpaperItem left, WallpaperItem right)
            {
                int byType = TypeOrder(left.type).CompareTo(TypeOrder(right.type));
                return byType != 0 ? byType : StringComparer.CurrentCultureIgnoreCase.Compare(left.title, right.title);
            });
            return new WallpaperPage
            {
                items = items.ToArray(),
                page = 1,
                pageSize = items.Count,
                total = items.Count
            };
        }

        public static PreviewDescriptor LoadDescriptor(WallpaperItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.workshopId)) return null;
            if (item.type != "scene" && item.type != "web") return null;
            string directory = Path.Combine(PackageCache.DirectoryPath, item.workshopId);
            string entry = ReadCompleteEntry(directory, item.workshopId);
            if (entry == null) return null;
            return new PreviewDescriptor
            {
                workshopId = item.workshopId,
                mode = item.type == "scene" ? "webwallgl" : "web-sandbox",
                type = item.type,
                resourceBaseUrl = "https://wallpaper.local/api/wallpapers/" + item.workshopId + "/resources",
                entry = entry
            };
        }

        public static Uri FindCachedVideo(string workshopId)
        {
            if (string.IsNullOrWhiteSpace(workshopId) || !Directory.Exists(VideoCache.DirectoryPath)) return null;
            foreach (string file in Directory.GetFiles(VideoCache.DirectoryPath))
            {
                if (!IsVideoCacheFile(file)) continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(file), workshopId, StringComparison.Ordinal)) continue;
                try
                {
                    if (new FileInfo(file).Length > 0) return new Uri(file, UriKind.Absolute);
                }
                catch { }
            }
            return null;
        }

        public static string GetLocalCachePath(WallpaperItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.workshopId)) return null;
            if (item.type == "scene" || item.type == "web")
            {
                if (LoadDescriptor(item) == null) return null;
                string directory = Path.Combine(PackageCache.DirectoryPath, item.workshopId);
                return Directory.Exists(directory) ? directory : null;
            }
            if (item.type == "video")
            {
                Uri file = FindCachedVideo(item.workshopId);
                return file == null ? null : file.LocalPath;
            }
            return null;
        }

        public static bool HasLocalCache(WallpaperItem item)
        {
            return GetLocalCachePath(item) != null;
        }

        public static bool DeleteLocalCache(WallpaperItem item, out string detail)
        {
            detail = null;
            string path = GetLocalCachePath(item);
            if (path == null) return false;
            detail = path;
            try
            {
                if (item.type == "video")
                {
                    foreach (string file in Directory.GetFiles(VideoCache.DirectoryPath))
                    {
                        if (!IsVideoCacheFile(file)) continue;
                        if (!string.Equals(Path.GetFileNameWithoutExtension(file), item.workshopId, StringComparison.Ordinal)) continue;
                        DeleteFileWithRetry(file);
                    }
                    return true;
                }

                string directory = Path.Combine(PackageCache.DirectoryPath, item.workshopId);
                DeleteDirectoryWithRetry(directory);
                string staging = directory + ".download";
                if (Directory.Exists(staging)) DeleteDirectoryWithRetry(staging);
                return true;
            }
            catch (Exception exception)
            {
                detail = exception.Message;
                return false;
            }
        }

        private static void DeleteFileWithRetry(string path)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                catch (IOException)
                {
                    if (attempt == 4) throw;
                    Thread.Sleep(120);
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt == 4) throw;
                    Thread.Sleep(120);
                }
            }
        }

        private static void DeleteDirectoryWithRetry(string path)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (Directory.Exists(path)) Directory.Delete(path, true);
                    return;
                }
                catch (IOException)
                {
                    if (attempt == 4) throw;
                    Thread.Sleep(120);
                }
                catch (UnauthorizedAccessException)
                {
                    if (attempt == 4) throw;
                    Thread.Sleep(120);
                }
            }
        }

        /// <summary>
        /// 在线列表拿到标题、类型和分级后记下来，之后离线时只用于给已缓存文件补充显示信息；
        /// 不会让没有本地缓存的条目出现在离线列表里。
        /// </summary>
        public static void RememberServerItems(WallpaperItem[] items)
        {
            if (items == null || items.Length == 0) return;
            try
            {
                var remembered = LoadRemembered();
                foreach (WallpaperItem item in items)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.workshopId)) continue;
                    remembered[item.workshopId] = new WallpaperItem
                    {
                        workshopId = item.workshopId,
                        title = item.title,
                        type = item.type,
                        contentRating = item.contentRating
                    };
                }
                Directory.CreateDirectory(Path.GetDirectoryName(MetadataPath));
                using (FileStream stream = File.Create(MetadataPath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(WallpaperItem[]));
                    serializer.WriteObject(stream, new List<WallpaperItem>(remembered.Values).ToArray());
                }
            }
            catch { }
        }

        private static WallpaperItem ReadPackage(string directory, string id)
        {
            string entry = ReadCompleteEntry(directory, id);
            if (entry == null) return null;

            string title = null;
            string type = null;
            string rating = null;
            try
            {
                string projectPath = Path.Combine(directory, "api", "wallpapers", id, "resources", "project.json");
                if (File.Exists(projectPath))
                {
                    using (FileStream stream = File.OpenRead(projectPath))
                    {
                        var serializer = new DataContractJsonSerializer(typeof(ProjectMetadata));
                        var project = serializer.ReadObject(stream) as ProjectMetadata;
                        if (project != null)
                        {
                            title = project.Title;
                            type = project.Type;
                            rating = project.ContentRating;
                        }
                    }
                }
            }
            catch { }

            type = NormalizeType(type);
            if (string.IsNullOrWhiteSpace(title)) title = "离线壁纸 " + id;
            if (string.IsNullOrWhiteSpace(type)) type = "web";
            rating = NormalizeRating(rating);
            return new WallpaperItem
            {
                workshopId = id,
                title = title.Trim(),
                type = type,
                contentRating = rating
            };
        }

        private static string ReadCompleteEntry(string directory, string id)
        {
            try
            {
                string marker = Path.Combine(directory, ".complete");
                if (!File.Exists(marker)) return null;
                string entry = File.ReadAllText(marker).Trim();
                if (entry.Length == 0 || Path.IsPathRooted(entry)) return null;
                string resources = Path.Combine(directory, "api", "wallpapers", id, "resources");
                string entryPath = Path.Combine(resources, entry.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(entryPath)) return null;
                return entry;
            }
            catch { return null; }
        }

        private static bool IsVideoCacheFile(string path)
        {
            if (path.EndsWith(".download", StringComparison.OrdinalIgnoreCase)) return false;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".mp4" || extension == ".m4v" || extension == ".mov" ||
                extension == ".webm" || extension == ".mkv" || extension == ".avi";
        }

        private static int TypeOrder(string type)
        {
            if (type == "scene") return 0;
            if (type == "web") return 1;
            if (type == "video") return 2;
            return 3;
        }

        private static string NormalizeType(string value)
        {
            string type = (value ?? string.Empty).Trim().ToLowerInvariant();
            if (type == "scene" || type == "web" || type == "video") return type;
            return null;
        }

        private static string NormalizeRating(string value)
        {
            string rating = (value ?? string.Empty).Trim().ToLowerInvariant().Replace("-", string.Empty).Replace("_", string.Empty).Replace(" ", string.Empty);
            if (rating == "everyone") return "everyone";
            if (rating == "pg13") return "pg13";
            if (rating == "mature") return "mature";
            return "unrated";
        }

        private static void ApplyRemembered(WallpaperItem item, Dictionary<string, WallpaperItem> remembered)
        {
            WallpaperItem known;
            if (!remembered.TryGetValue(item.workshopId, out known)) return;
            if (!string.IsNullOrWhiteSpace(known.title)) item.title = known.title;
            if (!string.IsNullOrWhiteSpace(known.type)) item.type = known.type;
            if (!string.IsNullOrWhiteSpace(known.contentRating)) item.contentRating = known.contentRating;
        }

        private static Dictionary<string, WallpaperItem> LoadRemembered()
        {
            var result = new Dictionary<string, WallpaperItem>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(MetadataPath)) return result;
                using (FileStream stream = File.OpenRead(MetadataPath))
                {
                    var serializer = new DataContractJsonSerializer(typeof(WallpaperItem[]));
                    var items = serializer.ReadObject(stream) as WallpaperItem[];
                    if (items != null)
                    {
                        foreach (WallpaperItem item in items)
                        {
                            if (item != null && !string.IsNullOrWhiteSpace(item.workshopId)) result[item.workshopId] = item;
                        }
                    }
                }
            }
            catch { }
            return result;
        }
    }
}
