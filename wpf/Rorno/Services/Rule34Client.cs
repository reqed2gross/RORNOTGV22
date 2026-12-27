using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using Rorno.Models;

namespace Rorno.Services
{
    public static class SmartTagHelper
    {
        public static readonly string[] PopularSuggestions =
        {
            "1girl",
            "cat",
            "animated",
            "video",
            "solo",
            "highres",
            "wallpaper",
            "dog",
            "cute",
            "scenery",
            "blue_eyes",
            "long_hair",
            "cat_ears",
            "fox",
            "wolf",
            "dragon",
            "night",
            "smile",
            "looking_at_viewer"
        };

        private static readonly Dictionary<string, string> RussianAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "кот", "cat" },
                { "котик", "cat" },
                { "кошка", "cat" },
                { "кошки", "cat" },
                { "котенок", "kitten" },
                { "котёнок", "kitten" },
                { "собака", "dog" },
                { "пес", "dog" },
                { "пёс", "dog" },
                { "щенок", "puppy" },
                { "девушка", "1girl" },
                { "девочка", "1girl" },
                { "тян", "1girl" },
                { "парень", "1boy" },
                { "мальчик", "1boy" },
                { "анимация", "animated" },
                { "гиф", "animated" },
                { "гифка", "animated" },
                { "видео", "video" },
                { "ролик", "video" },
                { "обои", "wallpaper" },
                { "фон", "wallpaper" },
                { "пейзаж", "scenery" },
                { "природа", "scenery" },
                { "ночь", "night" },
                { "милый", "cute" },
                { "милая", "cute" },
                { "соло", "solo" },
                { "одна", "solo" },
                { "лиса", "fox" },
                { "лис", "fox" },
                { "волк", "wolf" },
                { "дракон", "dragon" },
                { "кролик", "rabbit" },
                { "зайка", "rabbit" },
                { "неко", "cat_ears" },
                { "кошкодевочка", "cat_ears" },
                { "улыбка", "smile" },
                { "аниме", "anime" },
                { "качество", "highres" },
                { "арт", "highres" }
            };

        public static string NormalizeTags(string rawTags)
        {
            if (string.IsNullOrWhiteSpace(rawTags))
            {
                return string.Empty;
            }

            string normalized = rawTags.Replace(",", " ");
            string[] parts = normalized.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string rawPart in parts)
            {
                string token = rawPart.Trim();
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }

                bool negated = token.StartsWith("-", StringComparison.Ordinal) && token.Length > 1;
                string core = negated ? token.Substring(1) : token;

                string mapped;
                if (RussianAliases.TryGetValue(core, out mapped))
                {
                    core = mapped;
                }
                else
                {
                    core = core.ToLowerInvariant();
                }

                string finalToken = negated ? "-" + core : core;
                if (seen.Add(finalToken))
                {
                    result.Add(finalToken);
                }
            }

            return string.Join(" ", result);
        }

        public static string BuildApiTags(string rawTags, SortMode sortMode, MediaCategory category, IEnumerable<string> blacklistedTags = null)
        {
            string baseTags = NormalizeTags(rawTags);
            List<string> tokens = new List<string>();
            if (!string.IsNullOrWhiteSpace(baseTags))
            {
                tokens.AddRange(baseTags.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }

            if (blacklistedTags != null)
            {
                HashSet<string> existing = new HashSet<string>(tokens, StringComparer.OrdinalIgnoreCase);
                int addedExclusions = 0;
                foreach (string raw in blacklistedTags)
                {
                    string clean = (raw ?? string.Empty).Trim().TrimStart('-').ToLowerInvariant();
                    if (string.IsNullOrEmpty(clean))
                    {
                        continue;
                    }
                    string excl = "-" + clean;
                    if (!existing.Contains(clean) && existing.Add(excl))
                    {
                        tokens.Add(excl);
                        addedExclusions++;
                        if (addedExclusions >= 12)
                        {
                            break;
                        }
                    }
                }
            }

            bool hasVideoFilter = tokens.Any(t =>
                string.Equals(t, "video", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "-video", StringComparison.OrdinalIgnoreCase));

            if (!hasVideoFilter)
            {
                if (category == MediaCategory.Video)
                {
                    tokens.Add("video");
                }
                else if (category == MediaCategory.Photo)
                {
                    tokens.Add("-video");
                }
            }

            bool hasSort = tokens.Any(t => t.StartsWith("sort:", StringComparison.OrdinalIgnoreCase));
            if (!hasSort)
            {
                switch (sortMode)
                {
                    case SortMode.Popular:
                        tokens.Add("sort:score:desc");
                        break;
                    case SortMode.MostLiked:
                        if (!tokens.Any(t => t.StartsWith("score:", StringComparison.OrdinalIgnoreCase)))
                        {
                            tokens.Add("score:>=10");
                        }
                        tokens.Add("sort:score:desc");
                        break;
                    case SortMode.MostViewed:
                        tokens.Add("sort:updated:desc");
                        break;
                }
            }

            return string.Join(" ", tokens);
        }

        public static bool ContainsBlacklistedTag(PostItem post, IEnumerable<string> blacklistedTags)
        {
            if (post == null || blacklistedTags == null || string.IsNullOrWhiteSpace(post.Tags))
            {
                return false;
            }
            HashSet<string> postTags = new HashSet<string>(
                post.Tags.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);
            foreach (string raw in blacklistedTags)
            {
                string clean = (raw ?? string.Empty).Trim().TrimStart('-');
                if (!string.IsNullOrEmpty(clean) && postTags.Contains(clean))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<string> GetSuggestions(string currentInput, IEnumerable<string> searchHistory)
        {
            string query = (currentInput ?? string.Empty).Trim();
            string lastToken = query;
            int lastSpace = query.LastIndexOf(' ');
            if (lastSpace >= 0 && lastSpace < query.Length - 1)
            {
                lastToken = query.Substring(lastSpace + 1).Trim();
            }

            List<string> candidates = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Include Russian alias keys when user types Cyrillic
            if (!string.IsNullOrEmpty(lastToken))
            {
                foreach (KeyValuePair<string, string> pair in RussianAliases)
                {
                    if (pair.Key.StartsWith(lastToken, StringComparison.OrdinalIgnoreCase) && seen.Add(pair.Value))
                    {
                        candidates.Add(pair.Value);
                    }
                }
            }

            if (searchHistory != null)
            {
                foreach (string item in searchHistory)
                {
                    string h = (item ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(h))
                    {
                        continue;
                    }
                    if (string.IsNullOrEmpty(lastToken) ||
                        h.IndexOf(lastToken, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (seen.Add(h))
                        {
                            candidates.Add(h);
                        }
                    }
                }
            }

            foreach (string tag in PopularSuggestions)
            {
                if (string.IsNullOrEmpty(lastToken) ||
                    tag.IndexOf(lastToken, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (seen.Add(tag))
                    {
                        candidates.Add(tag);
                    }
                }
            }

            return candidates.Take(8).ToList();
        }
    }

    public class Rule34Client : IDisposable
    {
        private const string InternalEndpointEnvVar = "RORNO_API_ENDPOINT";
        private static readonly string[] VideoExtensions = { ".mp4", ".webm", ".mov", ".m4v" };

        private readonly HttpClient _httpClient;
        private readonly string _endpointUrl;

        public Rule34Client()
        {
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(25)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("RornoDesktop/1.0");

            string overrideUrl = Environment.GetEnvironmentVariable(InternalEndpointEnvVar);
            _endpointUrl = string.IsNullOrWhiteSpace(overrideUrl)
                ? "https://api.rule34.xxx/index.php"
                : overrideUrl.Trim();
        }

        public string LastRequestUrl { get; private set; }
        public int LastParsedCount { get; private set; }

        /// <summary>
        /// Strictly encodes a space-separated tag string for RFC 3986 query parameters:
        /// guarantees '(' -> %28, ')' -> %29, '!' -> %21, '\'' -> %27, '*' -> %2A
        /// even under .NET Framework 4.7.2 RFC 2396 URI rules, while preserving '_' verbatim.
        /// </summary>
        public static string EscapeTagQueryValue(string rawTags)
        {
            if (string.IsNullOrWhiteSpace(rawTags))
            {
                return string.Empty;
            }

            string[] tokens = rawTags.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> encodedTokens = new List<string>(tokens.Length);
            for (int i = 0; i < tokens.Length; i++)
            {
                string encoded = Uri.EscapeDataString(tokens[i])
                    .Replace("(", "%28")
                    .Replace(")", "%29")
                    .Replace("!", "%21")
                    .Replace("'", "%27")
                    .Replace("*", "%2A");
                encodedTokens.Add(encoded);
            }
            return string.Join("%20", encodedTokens);
        }

        public string BuildRequestUrl(
            string userId,
            string apiKey,
            string tags,
            int limit,
            int pageIndex)
        {
            int safeLimit = Math.Max(1, Math.Min(100, limit));
            int safePage = Math.Max(0, pageIndex);

            List<string> queryParts = new List<string>
            {
                "page=dapi",
                "s=post",
                "q=index",
                "json=1",
                "limit=" + safeLimit,
                "pid=" + safePage
            };

            if (!string.IsNullOrWhiteSpace(tags))
            {
                queryParts.Add("tags=" + EscapeTagQueryValue(tags));
            }
            if (!string.IsNullOrWhiteSpace(userId))
            {
                queryParts.Add("user_id=" + Uri.EscapeDataString(userId.Trim()));
            }
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                queryParts.Add("api_key=" + Uri.EscapeDataString(apiKey.Trim()));
            }

            return _endpointUrl + "?" + string.Join("&", queryParts);
        }

        private static string MaskSecrets(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return string.Empty;
            }
            int keyIdx = url.IndexOf("api_key=", StringComparison.OrdinalIgnoreCase);
            if (keyIdx < 0)
            {
                return url;
            }
            int valueStart = keyIdx + 8;
            int ampIdx = url.IndexOf('&', valueStart);
            return ampIdx < 0
                ? url.Substring(0, valueStart) + "***"
                : url.Substring(0, valueStart) + "***" + url.Substring(ampIdx);
        }

        public async Task<List<PostItem>> FetchPageAsync(
            string userId,
            string apiKey,
            string tags,
            int limit,
            int pageIndex,
            CancellationToken cancellationToken)
        {
            string requestUrl = BuildRequestUrl(userId, apiKey, tags, limit, pageIndex);
            string safeLogUrl = MaskSecrets(requestUrl);
            LastRequestUrl = safeLogUrl;
            LastParsedCount = 0;

            Debug.WriteLine("[Rule34Client] GET " + safeLogUrl);
            Trace.WriteLine("[Rule34Client] GET " + safeLogUrl);

            using (HttpResponseMessage response = await _httpClient.GetAsync(requestUrl, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                string payload = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(payload))
                {
                    Debug.WriteLine("[Rule34Client] HTTP " + (int)response.StatusCode + " empty payload -> 0 posts");
                    return new List<PostItem>();
                }

                string trimmed = payload.TrimStart();
                List<PostItem> parsed;
                if (trimmed.StartsWith("[", StringComparison.Ordinal) || trimmed.StartsWith("{", StringComparison.Ordinal))
                {
                    parsed = ParseJsonPosts(trimmed);
                }
                else if (trimmed.StartsWith("<", StringComparison.Ordinal))
                {
                    parsed = ParseXmlPosts(trimmed);
                }
                else
                {
                    string preview = trimmed.Length > 140 ? trimmed.Substring(0, 140) + "…" : trimmed;
                    throw new InvalidOperationException("Неожиданный ответ API: " + preview);
                }

                LastParsedCount = parsed.Count;
                string summary = string.Format(
                    "[Rule34Client] HTTP {0} | {1} chars | parsed={2} posts | tags='{3}' | pid={4}",
                    (int)response.StatusCode,
                    payload.Length,
                    parsed.Count,
                    tags ?? string.Empty,
                    Math.Max(0, pageIndex));
                Debug.WriteLine(summary);
                Trace.WriteLine(summary);
                return parsed;
            }
        }

        public async Task<string> DownloadMediaAsync(
            PostItem post,
            string destinationFolder,
            CancellationToken cancellationToken,
            int maxSizeMb = 0)
        {
            if (post == null || string.IsNullOrWhiteSpace(post.FileUrl))
            {
                throw new ArgumentException("У записи отсутствует ссылка на файл.");
            }
            if (string.IsNullOrWhiteSpace(destinationFolder))
            {
                throw new ArgumentException("Не выбрана папка для сохранения.");
            }
            if (!Directory.Exists(destinationFolder))
            {
                Directory.CreateDirectory(destinationFolder);
            }

            // Duplicate check on disk: link immediately if rorno_{id}.* already exists
            try
            {
                string[] existingMatches = Directory.GetFiles(destinationFolder, "rorno_" + post.Id + ".*", SearchOption.TopDirectoryOnly);
                foreach (string existingPath in existingMatches)
                {
                    if (existingPath.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                        existingPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    FileInfo existingInfo = new FileInfo(existingPath);
                    if (existingInfo.Exists && existingInfo.Length > 0)
                    {
                        post.FileSizeBytes = existingInfo.Length;
                        post.LocalPath = existingPath;
                        post.IsDownloaded = true;
                        post.StatusText = "Скачано";
                        return existingPath;
                    }
                }
            }
            catch (Exception)
            {
            }

            Uri fileUri;
            if (!Uri.TryCreate(post.FileUrl, UriKind.Absolute, out fileUri))
            {
                throw new InvalidOperationException("Некорректный адрес файла.");
            }

            string extension = Path.GetExtension(fileUri.AbsolutePath);
            if (string.IsNullOrWhiteSpace(extension))
            {
                extension = post.IsVideo ? ".mp4" : ".jpg";
            }

            string fileName = "rorno_" + post.Id + extension;
            string fullPath = Path.Combine(destinationFolder, fileName);
            string tempPath = fullPath + ".rorno.part";
            long maxBytes = maxSizeMb > 0 ? maxSizeMb * 1024L * 1024L : 0L;

            const int maxAttempts = 3;
            Exception lastError = null;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using (HttpResponseMessage response = await _httpClient.GetAsync(fileUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        long? totalLen = response.Content.Headers.ContentLength;
                        if (maxBytes > 0 && totalLen.HasValue && totalLen.Value > maxBytes)
                        {
                            throw new InvalidOperationException(
                                "Файл превышает лимит " + maxSizeMb + " МБ (" + MediaCacheService.FormatBytes(totalLen.Value) + ").");
                        }

                        byte[] buffer = new byte[81920];
                        long totalRead = 0;
                        DateTime started = DateTime.UtcNow;
                        DateTime lastTick = started;

                        using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (FileStream target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                        {
                            int read;
                            while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                            {
                                totalRead += read;
                                if (maxBytes > 0 && totalRead > maxBytes)
                                {
                                    throw new InvalidOperationException("Файл превысил лимит " + maxSizeMb + " МБ во время загрузки.");
                                }
                                await target.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);

                                DateTime now = DateTime.UtcNow;
                                if ((now - lastTick).TotalMilliseconds >= 120)
                                {
                                    double elapsedSec = Math.Max(0.05, (now - started).TotalSeconds);
                                    double speed = totalRead / elapsedSec;
                                    double pct = totalLen.HasValue && totalLen.Value > 0
                                        ? (totalRead * 100.0) / totalLen.Value
                                        : 50.0;
                                    MediaCacheService.ReportTransfer(true, pct, speed, post.DisplayId);
                                    lastTick = now;
                                }
                            }
                        }
                    }

                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                    }
                    File.Move(tempPath, fullPath);
                    MediaCacheService.ReportTransfer(false, 100.0, 0.0, string.Empty);

                    FileInfo info = new FileInfo(fullPath);
                    post.FileSizeBytes = info.Exists ? info.Length : 0;
                    post.LocalPath = fullPath;
                    post.IsDownloaded = true;
                    post.StatusText = "Скачано";
                    return fullPath;
                }
                catch (InvalidOperationException)
                {
                    MediaCacheService.SafeDeleteFile(tempPath);
                    MediaCacheService.ReportTransfer(false, 0.0, 0.0, string.Empty);
                    throw;
                }
                catch (OperationCanceledException)
                {
                    MediaCacheService.SafeDeleteFile(tempPath);
                    MediaCacheService.ReportTransfer(false, 0.0, 0.0, string.Empty);
                    throw;
                }
                catch (Exception ex)
                {
                    MediaCacheService.SafeDeleteFile(tempPath);
                    lastError = ex;
                    if (attempt < maxAttempts)
                    {
                        await Task.Delay(500 * attempt, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            MediaCacheService.ReportTransfer(false, 0.0, 0.0, string.Empty);
            throw lastError ?? new IOException("Не удалось скачать файл после " + maxAttempts + " попыток.");
        }

        private static List<PostItem> ParseJsonPosts(string json)
        {
            List<PostItem> items = new List<PostItem>();
            JToken root = JToken.Parse(json);
            JArray array = root as JArray;
            if (array == null)
            {
                JObject obj = root as JObject;
                if (obj != null && obj["post"] is JArray)
                {
                    array = (JArray)obj["post"];
                }
                else if (obj != null)
                {
                    string message = ReadString(obj, "message");
                    if (string.IsNullOrWhiteSpace(message))
                    {
                        message = ReadString(obj, "error");
                    }
                    if (string.IsNullOrWhiteSpace(message))
                    {
                        message = ReadString(obj, "reason");
                    }
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        throw new InvalidOperationException(message);
                    }
                    return items;
                }
                else
                {
                    return items;
                }
            }

            foreach (JToken token in array)
            {
                JObject obj = token as JObject;
                if (obj == null)
                {
                    continue;
                }

                string fileUrl = ReadString(obj, "file_url");
                string sampleUrl = ReadString(obj, "sample_url");
                string previewUrl = ReadString(obj, "preview_url");
                if (string.IsNullOrWhiteSpace(previewUrl))
                {
                    previewUrl = sampleUrl;
                }
                if (string.IsNullOrWhiteSpace(previewUrl))
                {
                    previewUrl = fileUrl;
                }

                PostItem post = new PostItem
                {
                    Id = ReadLong(obj, "id"),
                    Owner = ReadString(obj, "owner", "unknown"),
                    Tags = ReadString(obj, "tags"),
                    PreviewUrl = previewUrl,
                    SampleUrl = sampleUrl,
                    FileUrl = fileUrl,
                    Rating = ReadString(obj, "rating", "general"),
                    Width = ReadInt(obj, "width"),
                    Height = ReadInt(obj, "height"),
                    Score = ReadInt(obj, "score"),
                    IsVideo = IsVideoUrl(fileUrl),
                    CreatedAtText = FormatTimestamp(obj["change"]),
                    StatusText = "Готово"
                };

                if (post.Id > 0)
                {
                    items.Add(post);
                }
            }

            return items;
        }

        private static List<PostItem> ParseXmlPosts(string xml)
        {
            List<PostItem> items = new List<PostItem>();
            XDocument doc = XDocument.Parse(xml);
            foreach (XElement el in doc.Descendants("post"))
            {
                string fileUrl = (string)el.Attribute("file_url") ?? string.Empty;
                string sampleUrl = (string)el.Attribute("sample_url") ?? string.Empty;
                string previewUrl = (string)el.Attribute("preview_url") ?? (!string.IsNullOrWhiteSpace(sampleUrl) ? sampleUrl : fileUrl);
                long id;
                long.TryParse((string)el.Attribute("id"), out id);
                int width;
                int.TryParse((string)el.Attribute("width"), out width);
                int height;
                int.TryParse((string)el.Attribute("height"), out height);
                int score;
                int.TryParse((string)el.Attribute("score"), out score);

                if (id <= 0)
                {
                    continue;
                }

                items.Add(new PostItem
                {
                    Id = id,
                    Owner = (string)el.Attribute("creator_id") ?? "unknown",
                    Tags = (string)el.Attribute("tags") ?? string.Empty,
                    PreviewUrl = previewUrl,
                    SampleUrl = sampleUrl,
                    FileUrl = fileUrl,
                    Rating = (string)el.Attribute("rating") ?? "general",
                    Width = width,
                    Height = height,
                    Score = score,
                    IsVideo = IsVideoUrl(fileUrl),
                    CreatedAtText = (string)el.Attribute("created_at") ?? DateTime.UtcNow.ToString("yyyy-MM-dd"),
                    StatusText = "Готово"
                });
            }
            return items;
        }

        private static bool IsVideoUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            string lower = url.Split('?')[0].ToLowerInvariant();
            return VideoExtensions.Any(ext => lower.EndsWith(ext, StringComparison.Ordinal));
        }

        private static string ReadString(JObject obj, string name, string fallback = "")
        {
            JToken token = obj[name];
            if (token == null || token.Type == JTokenType.Null)
            {
                return fallback;
            }
            string val = token.ToString();
            return string.IsNullOrWhiteSpace(val) ? fallback : val;
        }

        private static long ReadLong(JObject obj, string name)
        {
            JToken token = obj[name];
            if (token == null || token.Type == JTokenType.Null)
            {
                return 0;
            }
            long result;
            return long.TryParse(token.ToString(), out result) ? result : 0;
        }

        private static int ReadInt(JObject obj, string name)
        {
            JToken token = obj[name];
            if (token == null || token.Type == JTokenType.Null)
            {
                return 0;
            }
            int result;
            return int.TryParse(token.ToString(), out result) ? result : 0;
        }

        private static string FormatTimestamp(JToken token)
        {
            long unix;
            if (token != null && long.TryParse(token.ToString(), out unix) && unix > 0)
            {
                try
                {
                    return DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime.ToString("yyyy-MM-dd");
                }
                catch (ArgumentOutOfRangeException)
                {
                }
            }
            return DateTime.UtcNow.ToString("yyyy-MM-dd");
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
