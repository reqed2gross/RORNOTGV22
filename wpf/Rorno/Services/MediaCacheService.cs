using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rorno.Services
{
    public class TransferStatusEventArgs : EventArgs
    {
        public bool IsActive { get; set; }
        public double ProgressPercent { get; set; }
        public double BytesPerSecond { get; set; }
        public string SpeedText { get; set; }
        public string Label { get; set; }
    }

    public struct VideoDownloadProgress
    {
        public long DownloadedBytes;
        public long? TotalBytes;
        public double BytesPerSecond;
        public double ProgressPercent;
        public double? EtaSeconds;
    }

    public static class MediaCacheService
    {
        private const int StreamBufferSize = 262144; // 256 KB
        private const int ImageBufferSize = 131072;  // 128 KB
        private static long _minParallelBytes = 2L * 1024L * 1024L; // 2 MB
        private static long _maxVideoCacheDiskBytes = 1536L * 1024L * 1024L; // 1.5 GB
        private static long _lastCacheTrimUtcTicks;
        private static volatile int _activeParallelSegments = 4;
        private static volatile bool _allowBackgroundVideoPrefetch = true;
        private static volatile bool _turboStreamEnabled;
        private static long _activeMaxPrefetchVideoBytes = 60L * 1024L * 1024L; // 60 MB
        private static volatile Rorno.Models.VideoStreamQuality _activeVideoQuality = Rorno.Models.VideoStreamQuality.P1080;

        public static Rorno.Models.VideoStreamQuality ActiveVideoQuality
        {
            get { return _activeVideoQuality; }
        }

        public static int ActiveParallelSegments
        {
            get { return _activeParallelSegments; }
        }

        public static bool IsTurboStreamEnabled
        {
            get { return _turboStreamEnabled; }
        }

        public static Rorno.Models.VideoStreamQuality GetEffectiveVideoQuality(Rorno.Models.VideoStreamQuality preferred)
        {
            return _turboStreamEnabled ? Rorno.Models.VideoStreamQuality.P480 : preferred;
        }

        public static void SetMaxVideoCacheMb(int maxMb)
        {
            int clamped = Math.Max(256, Math.Min(8192, maxMb));
            long nextBytes = clamped * 1024L * 1024L;
            Interlocked.Exchange(ref _maxVideoCacheDiskBytes, nextBytes);
            Task.Run(() => TrimVideoCacheIfNeeded(true));
        }

        public static void ApplyTurboStream(bool enabled, Rorno.Models.VideoStreamQuality preferredQuality)
        {
            _turboStreamEnabled = enabled;
            ApplyVideoQualityProfile(preferredQuality);
        }

        public static void ApplyVideoQualityProfile(Rorno.Models.VideoStreamQuality quality)
        {
            _activeVideoQuality = quality;
            if (_turboStreamEnabled)
            {
                _activeParallelSegments = 6;
                _allowBackgroundVideoPrefetch = true;
                Interlocked.Exchange(ref _minParallelBytes, 1024L * 1024L);
                Interlocked.Exchange(ref _activeMaxPrefetchVideoBytes, 40L * 1024L * 1024L);
                System.Diagnostics.Debug.WriteLine("[MediaCache] ApplyVideoQualityProfile quality=" + quality + " turbo=True -> activeParallelSegments=6 (overrides 1/2/4)");
                return;
            }
            Interlocked.Exchange(ref _minParallelBytes, 2L * 1024L * 1024L);
            switch (quality)
            {
                case Rorno.Models.VideoStreamQuality.P480:
                    _activeParallelSegments = 1;
                    _allowBackgroundVideoPrefetch = false;
                    Interlocked.Exchange(ref _activeMaxPrefetchVideoBytes, 0L);
                    break;
                case Rorno.Models.VideoStreamQuality.P720:
                    _activeParallelSegments = 2;
                    _allowBackgroundVideoPrefetch = true;
                    Interlocked.Exchange(ref _activeMaxPrefetchVideoBytes, 25L * 1024L * 1024L);
                    break;
                case Rorno.Models.VideoStreamQuality.P1080:
                default:
                    _activeParallelSegments = 4;
                    _allowBackgroundVideoPrefetch = true;
                    Interlocked.Exchange(ref _activeMaxPrefetchVideoBytes, 60L * 1024L * 1024L);
                    break;
            }
            System.Diagnostics.Debug.WriteLine("[MediaCache] ApplyVideoQualityProfile quality=" + quality + " turbo=False -> activeParallelSegments=" + _activeParallelSegments);
        }

        private static readonly HttpClient CacheHttpClient = CreateHttpClient();
        private static readonly SemaphoreSlim PrefetchSemaphore = new SemaphoreSlim(6, 6);

        private static readonly ConcurrentDictionary<string, Task<string>> InFlightImages =
            new ConcurrentDictionary<string, Task<string>>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, VideoDownloadEntry> InFlightVideos =
            new ConcurrentDictionary<string, VideoDownloadEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly object VideoMapLock = new object();
        private static readonly object PinnedLock = new object();
        private static readonly HashSet<string> PinnedVideoPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static readonly string ImageCacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rorno",
            "ImageCache");

        public static readonly string VideoCacheDir = Path.Combine(
            Path.GetTempPath(),
            "RornoVideoCache");

        public static event EventHandler<TransferStatusEventArgs> TransferStatusChanged;
        public static event Action<string, double, bool> VideoCacheProgressChanged;
        public static event Action<string, long> VideoSizeDiscovered;

        private sealed class VideoDownloadEntry
        {
            public readonly string FinalPath;
            public readonly string SourceUrl;
            public readonly CancellationTokenSource Cts;
            public readonly List<Action<VideoDownloadProgress>> Listeners = new List<Action<VideoDownloadProgress>>();
            public readonly object SyncRoot = new object();
            public Task<string> Task;
            public int WaiterCount;
            public string Label;
            public long LastBytes;
            public long? TotalBytes;
            public double LastSpeed;
            public double LastPercent;
            public long LastGlobalProgressTicks;

            public VideoDownloadEntry(string finalPath, string sourceUrl, string label)
            {
                FinalPath = finalPath;
                SourceUrl = sourceUrl ?? string.Empty;
                Label = label ?? string.Empty;
                Cts = new CancellationTokenSource();
            }

            public void NotifyProgress(long downloaded, long? total, double speed, double percent)
            {
                double? eta = null;
                if (total.HasValue && total.Value > downloaded && speed > 1024.0)
                {
                    eta = (total.Value - downloaded) / speed;
                }
                Action<VideoDownloadProgress>[] snapshot;
                VideoDownloadProgress payload = new VideoDownloadProgress
                {
                    DownloadedBytes = downloaded,
                    TotalBytes = total,
                    BytesPerSecond = speed,
                    ProgressPercent = percent,
                    EtaSeconds = eta
                };

                bool emitGlobal = false;
                long nowTicks = DateTime.UtcNow.Ticks;
                lock (SyncRoot)
                {
                    LastBytes = downloaded;
                    TotalBytes = total;
                    LastSpeed = speed;
                    LastPercent = percent;
                    if (LastGlobalProgressTicks == 0L || (nowTicks - LastGlobalProgressTicks) >= TimeSpan.TicksPerMillisecond * 150)
                    {
                        LastGlobalProgressTicks = nowTicks;
                        emitGlobal = true;
                    }
                    snapshot = Listeners.Count > 0 ? Listeners.ToArray() : null;
                }

                if (snapshot != null)
                {
                    for (int i = 0; i < snapshot.Length; i++)
                    {
                        try
                        {
                            snapshot[i](payload);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }

                if (emitGlobal && !string.IsNullOrEmpty(SourceUrl))
                {
                    ReportVideoCacheProgress(SourceUrl, percent, false);
                }
            }
        }

        private static HttpClient CreateHttpClient()
        {
            HttpClientHandler handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = true
            };
            HttpClient client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(4)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("RornoDesktop/1.0");
            client.DefaultRequestHeaders.ConnectionClose = false;
            return client;
        }

        public static void EnsureDirectories()
        {
            try
            {
                if (!Directory.Exists(ImageCacheDir))
                {
                    Directory.CreateDirectory(ImageCacheDir);
                }
                if (!Directory.Exists(VideoCacheDir))
                {
                    Directory.CreateDirectory(VideoCacheDir);
                }
            }
            catch (Exception)
            {
            }
        }

        public static string FormatSpeed(double bytesPerSecond)
        {
            if (bytesPerSecond <= 1024.0)
            {
                return string.Empty;
            }
            double mbps = bytesPerSecond / (1024.0 * 1024.0);
            if (mbps >= 0.1)
            {
                return mbps.ToString("0.0") + " МБ/с";
            }
            return (bytesPerSecond / 1024.0).ToString("0") + " КБ/с";
        }

        public static void ReportTransfer(bool isActive, double progressPercent, double bytesPerSecond, string label)
        {
            EventHandler<TransferStatusEventArgs> handler = TransferStatusChanged;
            if (handler == null)
            {
                return;
            }
            string speedText = isActive ? FormatSpeed(bytesPerSecond) : string.Empty;

            handler(null, new TransferStatusEventArgs
            {
                IsActive = isActive,
                ProgressPercent = Math.Max(0.0, Math.Min(100.0, progressPercent)),
                BytesPerSecond = bytesPerSecond,
                SpeedText = speedText,
                Label = label ?? string.Empty
            });
        }

        private static void ReportVideoCacheProgress(string url, double percent, bool isCompleted)
        {
            Action<string, double, bool> handler = VideoCacheProgressChanged;
            if (handler == null || string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            try
            {
                handler(url, Math.Max(0.0, Math.Min(100.0, percent)), isCompleted);
            }
            catch (Exception)
            {
            }
        }

        private static void ReportVideoSizeDiscovered(string url, long totalBytes)
        {
            Action<string, long> handler = VideoSizeDiscovered;
            if (handler == null || string.IsNullOrWhiteSpace(url) || totalBytes <= 0L)
            {
                return;
            }
            try
            {
                handler(url, totalBytes);
            }
            catch (Exception)
            {
            }
        }

        public static void SetPinnedVideoUrls(IEnumerable<string> urls)
        {
            lock (PinnedLock)
            {
                PinnedVideoPaths.Clear();
                if (urls == null)
                {
                    return;
                }
                foreach (string raw in urls)
                {
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        PinnedVideoPaths.Add(GetVideoCachePath(raw.Trim()));
                    }
                }
            }
        }

        public static bool IsVideoPinned(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            string path = GetVideoCachePath(url.Trim());
            lock (PinnedLock)
            {
                return PinnedVideoPaths.Contains(path);
            }
        }

        private static bool IsVideoPathPinned(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return false;
            }
            lock (PinnedLock)
            {
                return PinnedVideoPaths.Contains(fullPath);
            }
        }

        public static bool IsVideoCachedFast(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            try
            {
                if (File.Exists(url))
                {
                    return true;
                }
                string path = GetVideoCachePath(url);
                FileInfo info = new FileInfo(path);
                return info.Exists && info.Length > 1024;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool TryGetVideoBufferingProgress(string url, out double percent)
        {
            percent = 0.0;
            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            string path = GetVideoCachePath(url);
            VideoDownloadEntry entry;
            if (InFlightVideos.TryGetValue(path, out entry))
            {
                lock (entry.SyncRoot)
                {
                    percent = entry.LastPercent;
                }
                return true;
            }
            return false;
        }

        public static string GetHashKey(string input)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? string.Empty));
                StringBuilder sb = new StringBuilder(24);
                for (int i = 0; i < 12; i++)
                {
                    sb.Append(bytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string GetImageCachePath(string url, int decodeWidth)
        {
            string ext = ".img";
            if (!string.IsNullOrWhiteSpace(url))
            {
                Uri uri;
                if (Uri.TryCreate(url, UriKind.Absolute, out uri))
                {
                    string rawExt = Path.GetExtension(uri.AbsolutePath);
                    if (!string.IsNullOrWhiteSpace(rawExt) && rawExt.Length <= 5)
                    {
                        ext = rawExt.ToLowerInvariant();
                    }
                }
            }
            return Path.Combine(ImageCacheDir, GetHashKey(decodeWidth + "|" + url) + ext);
        }

        public static string GetVideoCachePath(string url)
        {
            string ext = ".mp4";
            if (!string.IsNullOrWhiteSpace(url))
            {
                Uri uri;
                if (Uri.TryCreate(url, UriKind.Absolute, out uri))
                {
                    string rawExt = Path.GetExtension(uri.AbsolutePath);
                    if (!string.IsNullOrWhiteSpace(rawExt) && rawExt.Length <= 5)
                    {
                        ext = rawExt.ToLowerInvariant();
                    }
                }
            }
            return Path.Combine(VideoCacheDir, GetHashKey(url) + ext);
        }

        public static string GetLocalVideoPathIfCached(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return string.Empty;
            }
            try
            {
                if (File.Exists(url))
                {
                    return url;
                }
                string path = GetVideoCachePath(url);
                FileInfo info = new FileInfo(path);
                if (info.Exists && info.Length > 1024)
                {
                    try
                    {
                        File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                    }
                    catch (Exception)
                    {
                    }
                    return path;
                }
            }
            catch (Exception)
            {
            }
            return string.Empty;
        }

        private static string CreateUniqueTempPath(string targetPath)
        {
            return targetPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
        }

        private static string FinalizeTempFile(string tempPath, string targetPath, long minBytes)
        {
            try
            {
                FileInfo tempInfo = new FileInfo(tempPath);
                if (!tempInfo.Exists || tempInfo.Length < minBytes)
                {
                    SafeDeleteFile(tempPath);
                    return string.Empty;
                }

                FileInfo existing = new FileInfo(targetPath);
                if (existing.Exists && existing.Length >= minBytes)
                {
                    SafeDeleteFile(tempPath);
                    return targetPath;
                }

                if (existing.Exists)
                {
                    SafeDeleteFile(targetPath);
                }

                File.Move(tempPath, targetPath);
                return targetPath;
            }
            catch (IOException)
            {
                SafeDeleteFile(tempPath);
                try
                {
                    FileInfo info = new FileInfo(targetPath);
                    if (info.Exists && info.Length >= minBytes)
                    {
                        return targetPath;
                    }
                }
                catch (Exception)
                {
                }
                return string.Empty;
            }
            catch (Exception)
            {
                SafeDeleteFile(tempPath);
                return string.Empty;
            }
        }

        public static Task<string> CacheImageToDiskAsync(string url, int decodeWidth, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return Task.FromResult(string.Empty);
            }
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.IsFile)
            {
                return Task.FromResult(string.Empty);
            }
            EnsureDirectories();
            string targetPath = GetImageCachePath(url, decodeWidth);
            try
            {
                FileInfo existing = new FileInfo(targetPath);
                if (existing.Exists && existing.Length > 256)
                {
                    return Task.FromResult(targetPath);
                }
            }
            catch (Exception)
            {
            }

            // Single-flight deduplication prevents multiple cards from racing on the same image temp file
            return InFlightImages.GetOrAdd(targetPath, key => DownloadImageCoreAsync(uri, key));
        }

        private static async Task<string> DownloadImageCoreAsync(Uri uri, string targetPath)
        {
            string partPath = CreateUniqueTempPath(targetPath);
            try
            {
                using (HttpResponseMessage resp = await CacheHttpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                    {
                        return string.Empty;
                    }
                    using (Stream source = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (FileStream target = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, ImageBufferSize, true))
                    {
                        await source.CopyToAsync(target, ImageBufferSize).ConfigureAwait(false);
                    }
                }
                return FinalizeTempFile(partPath, targetPath, 256);
            }
            catch (Exception)
            {
                SafeDeleteFile(partPath);
                return string.Empty;
            }
            finally
            {
                Task<string> ignored;
                InFlightImages.TryRemove(targetPath, out ignored);
            }
        }

        public static Task PrefetchPostMediaAsync(string previewUrl, string fileUrl, bool isVideo, CancellationToken token)
        {
            return PrefetchPostMediaAsync(previewUrl, string.Empty, fileUrl, isVideo, token);
        }

        public static async Task PrefetchPostMediaAsync(string previewUrl, string sampleUrl, string fileUrl, bool isVideo, CancellationToken token)
        {
            if (!await PrefetchSemaphore.WaitAsync(0, token).ConfigureAwait(false))
            {
                return;
            }
            try
            {
                if (!string.IsNullOrWhiteSpace(previewUrl))
                {
                    await CacheImageToDiskAsync(previewUrl, 640, token).ConfigureAwait(false);
                }
                if (!isVideo && !string.IsNullOrWhiteSpace(sampleUrl) && !string.Equals(sampleUrl, previewUrl, StringComparison.OrdinalIgnoreCase))
                {
                    await CacheImageToDiskAsync(sampleUrl, 1280, token).ConfigureAwait(false);
                }
                if (!isVideo && !string.IsNullOrWhiteSpace(fileUrl) &&
                    !string.Equals(fileUrl, previewUrl, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(fileUrl, sampleUrl, StringComparison.OrdinalIgnoreCase))
                {
                    await CacheImageToDiskAsync(fileUrl, 1600, token).ConfigureAwait(false);
                }
                else if (isVideo && !string.IsNullOrWhiteSpace(fileUrl))
                {
                    await PrefetchVideoAsync(fileUrl, token).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                PrefetchSemaphore.Release();
            }
        }

        /// <summary>
        /// Single-flight video downloader shared across player, hover-trailer, and background prefetch.
        /// Eliminates concurrent .mp4.tmp file locks and accelerates large MP4 downloads via parallel HTTP ranges.
        /// </summary>
        public static async Task<string> DownloadVideoWithProgressAsync(
            Uri remoteUri,
            string label,
            CancellationToken callerToken,
            Action<VideoDownloadProgress> onProgress)
        {
            if (remoteUri == null || remoteUri.IsFile)
            {
                return string.Empty;
            }

            EnsureDirectories();
            string finalPath = GetVideoCachePath(remoteUri.AbsoluteUri);
            try
            {
                FileInfo existing = new FileInfo(finalPath);
                if (existing.Exists && existing.Length > 1024)
                {
                    return finalPath;
                }
            }
            catch (Exception)
            {
            }

            VideoDownloadEntry entry;
            bool isCreator = false;
            lock (VideoMapLock)
            {
                if (!InFlightVideos.TryGetValue(finalPath, out entry))
                {
                    entry = new VideoDownloadEntry(finalPath, remoteUri.AbsoluteUri, label);
                    entry.WaiterCount = 1;
                    if (onProgress != null)
                    {
                        entry.Listeners.Add(onProgress);
                    }
                    entry.Task = DownloadVideoEntryAsync(remoteUri, entry, false);
                    InFlightVideos[finalPath] = entry;
                    isCreator = true;
                }
                else
                {
                    lock (entry.SyncRoot)
                    {
                        entry.WaiterCount++;
                        if (!string.IsNullOrWhiteSpace(label))
                        {
                            entry.Label = label;
                        }
                        if (onProgress != null)
                        {
                            entry.Listeners.Add(onProgress);
                            if (entry.LastBytes > 0)
                            {
                                onProgress(new VideoDownloadProgress
                                {
                                    DownloadedBytes = entry.LastBytes,
                                    TotalBytes = entry.TotalBytes,
                                    BytesPerSecond = entry.LastSpeed,
                                    ProgressPercent = entry.LastPercent
                                });
                            }
                        }
                    }
                }
            }

            if (isCreator && onProgress != null)
            {
                onProgress(new VideoDownloadProgress
                {
                    DownloadedBytes = 0,
                    TotalBytes = null,
                    BytesPerSecond = 0.0,
                    ProgressPercent = 0.0
                });
            }

            try
            {
                if (callerToken.CanBeCanceled)
                {
                    TaskCompletionSource<bool> cancelTcs = new TaskCompletionSource<bool>();
                    using (callerToken.Register(() => cancelTcs.TrySetResult(true)))
                    {
                        Task finished = await Task.WhenAny(entry.Task, cancelTcs.Task).ConfigureAwait(false);
                        if (finished == cancelTcs.Task)
                        {
                            callerToken.ThrowIfCancellationRequested();
                        }
                    }
                }
                return await entry.Task.ConfigureAwait(false);
            }
            finally
            {
                bool shouldReportInactive = false;
                lock (entry.SyncRoot)
                {
                    if (onProgress != null)
                    {
                        entry.Listeners.Remove(onProgress);
                    }
                    entry.WaiterCount--;
                    if (entry.WaiterCount <= 0 && !entry.Task.IsCompleted)
                    {
                        shouldReportInactive = true;
                    }
                }
                if (shouldReportInactive)
                {
                    ReportTransfer(false, 0.0, 0.0, string.Empty);
                }
            }
        }

        private static async Task PrefetchVideoAsync(string url, CancellationToken token)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.IsFile)
            {
                return;
            }
            EnsureDirectories();
            string finalPath = GetVideoCachePath(url);
            try
            {
                FileInfo existing = new FileInfo(finalPath);
                if (existing.Exists && existing.Length > 1024)
                {
                    return;
                }
            }
            catch (Exception)
            {
            }

            VideoDownloadEntry entry;
            lock (VideoMapLock)
            {
                if (InFlightVideos.TryGetValue(finalPath, out entry))
                {
                    // Already downloading — wait cleanly without opening a second .tmp file
                }
                else
                {
                    entry = new VideoDownloadEntry(finalPath, uri.AbsoluteUri, string.Empty);
                    entry.Task = DownloadVideoEntryAsync(uri, entry, true);
                    InFlightVideos[finalPath] = entry;
                }
            }

            try
            {
                if (token.CanBeCanceled)
                {
                    TaskCompletionSource<bool> cancelTcs = new TaskCompletionSource<bool>();
                    using (token.Register(() => cancelTcs.TrySetResult(true)))
                    {
                        Task finished = await Task.WhenAny(entry.Task, cancelTcs.Task).ConfigureAwait(false);
                        if (finished == cancelTcs.Task)
                        {
                            return;
                        }
                    }
                }
                await entry.Task.ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        public static void PrewarmFeedVideos(IEnumerable<Rorno.Models.PostItem> posts, int maxCount)
        {
            if (!_allowBackgroundVideoPrefetch || posts == null || maxCount <= 0)
            {
                return;
            }
            int queued = 0;
            foreach (Rorno.Models.PostItem post in posts)
            {
                if (post == null || !post.IsVideo)
                {
                    continue;
                }
                string url = post.ResolveVideoUrl(GetEffectiveVideoQuality(_activeVideoQuality));
                if (string.IsNullOrWhiteSpace(url) || !string.IsNullOrEmpty(GetLocalVideoPathIfCached(url)))
                {
                    continue;
                }
                string capturedUrl = url;
                string capturedPreview = post.PreviewUrl;
                Task.Run(() => PrefetchPostMediaAsync(capturedPreview, string.Empty, capturedUrl, true, CancellationToken.None));
                queued++;
                if (queued >= maxCount)
                {
                    break;
                }
            }
        }

        private static async Task<string> DownloadVideoEntryAsync(Uri remoteUri, VideoDownloadEntry entry, bool isBackgroundPrefetch)
        {
            string tempPath = CreateUniqueTempPath(entry.FinalPath);
            try
            {
                bool downloaded = false;
                bool skipBackground = false;
                int segments = _activeParallelSegments;
                long maxPrefetch = Interlocked.Read(ref _activeMaxPrefetchVideoBytes);

                // Zero-extra-RTT probe: open GET Range: bytes=0- directly.
                // On 206 Partial Content we learn totalBytes & reuse the open stream for segment 0 immediately!
                // On 200 OK we stream directly from the already-open response with no reconnect.
                HttpResponseMessage probeResp = null;
                try
                {
                    using (HttpRequestMessage probeReq = new HttpRequestMessage(HttpMethod.Get, remoteUri))
                    {
                        probeReq.Headers.Range = new RangeHeaderValue(0, null);
                        probeResp = await CacheHttpClient.SendAsync(probeReq, HttpCompletionOption.ResponseHeadersRead, entry.Cts.Token).ConfigureAwait(false);
                    }

                    if (probeResp.StatusCode == HttpStatusCode.PartialContent)
                    {
                        long? totalBytes = probeResp.Content.Headers.ContentRange != null
                            ? probeResp.Content.Headers.ContentRange.Length
                            : probeResp.Content.Headers.ContentLength;

                        if (totalBytes.HasValue && totalBytes.Value > 0L)
                        {
                            ReportVideoSizeDiscovered(remoteUri.AbsoluteUri, totalBytes.Value);
                        }

                        if (isBackgroundPrefetch && (!_allowBackgroundVideoPrefetch || (totalBytes.HasValue && totalBytes.Value > maxPrefetch)))
                        {
                            if (ShouldSkipBackgroundEntry(entry))
                            {
                                skipBackground = true;
                            }
                        }

                        if (!skipBackground)
                        {
                            long minParallel = Interlocked.Read(ref _minParallelBytes);
                            if (segments > 1 && totalBytes.HasValue && totalBytes.Value >= minParallel)
                            {
                                System.Diagnostics.Debug.WriteLine("[MediaCache] DownloadVideoEntryAsync starting parallel download: segments=" + segments + " totalBytes=" + totalBytes.Value + " status=206");
                                HttpResponseMessage seg0Resp = probeResp;
                                probeResp = null;
                                downloaded = await TryDownloadParallelRangesWithFirstStreamAsync(
                                    remoteUri,
                                    tempPath,
                                    totalBytes.Value,
                                    segments,
                                    seg0Resp,
                                    entry).ConfigureAwait(false);
                                if (!downloaded)
                                {
                                    System.Diagnostics.Debug.WriteLine("[MediaCache] DownloadVideoEntryAsync parallel download failed (segments=" + segments + "); deleting temp and falling back.");
                                    SafeDeleteFile(tempPath);
                                }
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine("[MediaCache] DownloadVideoEntryAsync using 1 stream: configuredSegments=" + segments + " totalBytes=" + (totalBytes.HasValue ? totalBytes.Value.ToString() : "unknown") + " minParallel=" + minParallel + " status=206");
                                HttpResponseMessage directResp = probeResp;
                                probeResp = null;
                                using (directResp)
                                {
                                    await StreamResponseToFileAsync(directResp, totalBytes, tempPath, entry).ConfigureAwait(false);
                                }
                                downloaded = true;
                            }
                        }
                    }
                    else if (probeResp.IsSuccessStatusCode)
                    {
                        long? totalBytes = probeResp.Content.Headers.ContentLength;
                        System.Diagnostics.Debug.WriteLine("[MediaCache] DownloadVideoEntryAsync server returned status=" + (int)probeResp.StatusCode + " (no 206 Range support); forcing 1 stream (configured=" + segments + ")");
                        if (totalBytes.HasValue && totalBytes.Value > 0L)
                        {
                            ReportVideoSizeDiscovered(remoteUri.AbsoluteUri, totalBytes.Value);
                        }
                        if (isBackgroundPrefetch && (!_allowBackgroundVideoPrefetch || (totalBytes.HasValue && totalBytes.Value > maxPrefetch)))
                        {
                            if (ShouldSkipBackgroundEntry(entry))
                            {
                                skipBackground = true;
                            }
                        }

                        if (!skipBackground)
                        {
                            HttpResponseMessage directResp = probeResp;
                            probeResp = null;
                            using (directResp)
                            {
                                await StreamResponseToFileAsync(directResp, totalBytes, tempPath, entry).ConfigureAwait(false);
                            }
                            downloaded = true;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception)
                {
                    SafeDeleteFile(tempPath);
                }
                finally
                {
                    if (probeResp != null)
                    {
                        probeResp.Dispose();
                    }
                }

                if (skipBackground)
                {
                    return string.Empty;
                }

                if (!downloaded)
                {
                    await DownloadSingleStreamAsync(remoteUri, tempPath, entry).ConfigureAwait(false);
                }

                string result = FinalizeTempFile(tempPath, entry.FinalPath, 1024);
                if (!string.IsNullOrEmpty(result))
                {
                    ReportVideoCacheProgress(entry.SourceUrl, 100.0, true);
                    ReportTransfer(false, 100.0, 0.0, string.Empty);
                    Task.Run(() => TrimVideoCacheIfNeeded(false));
                }
                return result;
            }
            catch (Exception)
            {
                SafeDeleteFile(tempPath);
                throw;
            }
            finally
            {
                lock (VideoMapLock)
                {
                    VideoDownloadEntry current;
                    if (InFlightVideos.TryGetValue(entry.FinalPath, out current) && ReferenceEquals(current, entry))
                    {
                        VideoDownloadEntry ignored;
                        InFlightVideos.TryRemove(entry.FinalPath, out ignored);
                    }
                }
                entry.Cts.Dispose();
            }
        }

        private static bool ShouldSkipBackgroundEntry(VideoDownloadEntry entry)
        {
            lock (VideoMapLock)
            {
                bool hasWaiters;
                lock (entry.SyncRoot)
                {
                    hasWaiters = entry.WaiterCount > 0;
                }
                if (!hasWaiters)
                {
                    VideoDownloadEntry ignored;
                    InFlightVideos.TryRemove(entry.FinalPath, out ignored);
                    return true;
                }
            }
            return false;
        }

        private static async Task StreamResponseToFileAsync(HttpResponseMessage response, long? totalBytes, string tempPath, VideoDownloadEntry entry)
        {
            byte[] buffer = new byte[StreamBufferSize];
            long totalRead = 0;
            DateTime started = DateTime.UtcNow;
            DateTime lastUi = started;

            using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (FileStream target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, StreamBufferSize, true))
            {
                int read;
                while ((read = await source.ReadAsync(buffer, 0, buffer.Length, entry.Cts.Token).ConfigureAwait(false)) > 0)
                {
                    totalRead += read;
                    await target.WriteAsync(buffer, 0, read, entry.Cts.Token).ConfigureAwait(false);

                    DateTime now = DateTime.UtcNow;
                    if ((now - lastUi).TotalMilliseconds >= 85)
                    {
                        double elapsed = Math.Max(0.05, (now - started).TotalSeconds);
                        double speed = totalRead / elapsed;
                        double pct = (totalBytes.HasValue && totalBytes.Value > 0)
                            ? Math.Min(100.0, (totalRead * 100.0) / totalBytes.Value)
                            : 45.0;
                        entry.NotifyProgress(totalRead, totalBytes, speed, pct);
                        if (entry.WaiterCount > 0)
                        {
                            ReportTransfer(true, pct, speed, entry.Label);
                        }
                        lastUi = now;
                    }
                }
            }
        }

        private static async Task<bool> TryDownloadParallelRangesWithFirstStreamAsync(
            Uri remoteUri,
            string tempPath,
            long totalBytes,
            int segments,
            HttpResponseMessage firstResponse,
            VideoDownloadEntry entry)
        {
            long chunkSize = totalBytes / segments;
            if (chunkSize < 262144L)
            {
                if (firstResponse != null)
                {
                    firstResponse.Dispose();
                }
                return false;
            }

            long totalRead = 0;
            DateTime started = DateTime.UtcNow;
            long lastUiTicks = started.Ticks;
            object fileLock = new object();

            try
            {
                using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, StreamBufferSize, true))
                {
                    fs.SetLength(totalBytes);

                    Task<bool>[] workers = new Task<bool>[segments];
                    for (int i = 0; i < segments; i++)
                    {
                        long start = i * chunkSize;
                        long end = (i == segments - 1) ? (totalBytes - 1) : (start + chunkSize - 1);
                        HttpResponseMessage initialResp = (i == 0) ? firstResponse : null;
                        if (i == 0)
                        {
                            firstResponse = null;
                        }
                        workers[i] = DownloadSegmentAsync(
                            remoteUri,
                            fs,
                            fileLock,
                            start,
                            end,
                            totalBytes,
                            started,
                            initialResp,
                            entry,
                            () => Interlocked.Read(ref totalRead),
                            delta => Interlocked.Add(ref totalRead, delta),
                            () => lastUiTicks,
                            (expected, next) => Interlocked.CompareExchange(ref lastUiTicks, next, expected) == expected);
                    }

                    bool[] results = await Task.WhenAll(workers).ConfigureAwait(false);
                    for (int i = 0; i < results.Length; i++)
                    {
                        if (!results[i])
                        {
                            return false;
                        }
                    }
                    await fs.FlushAsync(entry.Cts.Token).ConfigureAwait(false);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (firstResponse != null)
                {
                    firstResponse.Dispose();
                }
            }
        }

        private static async Task<bool> DownloadSegmentAsync(
            Uri remoteUri,
            FileStream target,
            object fileLock,
            long start,
            long end,
            long totalBytes,
            DateTime started,
            HttpResponseMessage initialResponse,
            VideoDownloadEntry entry,
            Func<long> getTotalRead,
            Action<long> addTotalRead,
            Func<long> getLastUiTicks,
            Func<long, long, bool> trySwapLastUiTicks)
        {
            long offset = start;
            HttpResponseMessage respToUse = initialResponse;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    HttpResponseMessage resp = respToUse;
                    respToUse = null;

                    if (resp == null)
                    {
                        using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, remoteUri))
                        {
                            req.Headers.Range = new RangeHeaderValue(offset, end);
                            resp = await CacheHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, entry.Cts.Token).ConfigureAwait(false);
                        }
                    }

                    using (resp)
                    {
                        if (resp.StatusCode != HttpStatusCode.PartialContent)
                        {
                            return false;
                        }
                        byte[] buffer = new byte[StreamBufferSize];
                        using (Stream source = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        {
                            int read;
                            while (offset <= end && (read = await source.ReadAsync(buffer, 0, buffer.Length, entry.Cts.Token).ConfigureAwait(false)) > 0)
                            {
                                long remaining = (end - offset) + 1;
                                int toWrite = read > remaining ? (int)remaining : read;
                                if (toWrite <= 0)
                                {
                                    break;
                                }
                                lock (fileLock)
                                {
                                    target.Seek(offset, SeekOrigin.Begin);
                                    target.Write(buffer, 0, toWrite);
                                }
                                offset += toWrite;
                                addTotalRead(toWrite);

                                DateTime now = DateTime.UtcNow;
                                long prevTicks = getLastUiTicks();
                                if ((now.Ticks - prevTicks) >= TimeSpan.TicksPerMillisecond * 85 && trySwapLastUiTicks(prevTicks, now.Ticks))
                                {
                                    long current = getTotalRead();
                                    double elapsed = Math.Max(0.05, (now - started).TotalSeconds);
                                    double speed = current / elapsed;
                                    double pct = Math.Min(100.0, (current * 100.0) / totalBytes);
                                    entry.NotifyProgress(current, totalBytes, speed, pct);
                                    if (entry.WaiterCount > 0)
                                    {
                                        ReportTransfer(true, pct, speed, entry.Label);
                                    }
                                }
                            }
                        }
                    }

                    if (offset > end)
                    {
                        return true;
                    }
                }
                catch (OperationCanceledException)
                {
                    if (respToUse != null)
                    {
                        respToUse.Dispose();
                    }
                    throw;
                }
                catch (Exception)
                {
                    if (respToUse != null)
                    {
                        respToUse.Dispose();
                        respToUse = null;
                    }
                    if (attempt == 1)
                    {
                        return false;
                    }
                }
            }
            return offset > end;
        }

        private static void TrimVideoCacheIfNeeded(bool force)
        {
            long nowTicks = DateTime.UtcNow.Ticks;
            long prevTicks = Interlocked.Read(ref _lastCacheTrimUtcTicks);
            if (!force && prevTicks != 0 && (nowTicks - prevTicks) < TimeSpan.TicksPerSecond * 30)
            {
                return;
            }
            if (!force && Interlocked.CompareExchange(ref _lastCacheTrimUtcTicks, nowTicks, prevTicks) != prevTicks)
            {
                return;
            }
            if (force)
            {
                Interlocked.Exchange(ref _lastCacheTrimUtcTicks, nowTicks);
            }
            long maxBytes = Interlocked.Read(ref _maxVideoCacheDiskBytes);
            try
            {
                if (!Directory.Exists(VideoCacheDir))
                {
                    return;
                }
                DirectoryInfo dir = new DirectoryInfo(VideoCacheDir);
                FileInfo[] files = dir.GetFiles("*", SearchOption.TopDirectoryOnly);
                long total = 0L;
                List<FileInfo> candidates = new List<FileInfo>(files.Length);
                for (int i = 0; i < files.Length; i++)
                {
                    FileInfo fi = files[i];
                    if (fi.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    total += fi.Length;
                    candidates.Add(fi);
                }
                if (total <= maxBytes)
                {
                    return;
                }
                candidates.Sort((a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
                for (int i = 0; i < candidates.Count && total > maxBytes; i++)
                {
                    FileInfo fi = candidates[i];
                    if (InFlightVideos.ContainsKey(fi.FullName) || IsVideoPathPinned(fi.FullName))
                    {
                        continue;
                    }
                    long len = fi.Length;
                    if (SafeDeleteFile(fi.FullName))
                    {
                        total -= len;
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static async Task DownloadSingleStreamAsync(Uri remoteUri, string tempPath, VideoDownloadEntry entry)
        {
            using (HttpResponseMessage response = await CacheHttpClient.GetAsync(remoteUri, HttpCompletionOption.ResponseHeadersRead, entry.Cts.Token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long? totalBytes = response.Content.Headers.ContentLength;
                byte[] buffer = new byte[StreamBufferSize];
                long totalRead = 0;
                DateTime started = DateTime.UtcNow;
                DateTime lastUi = started;

                using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (FileStream target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, StreamBufferSize, true))
                {
                    int read;
                    while ((read = await source.ReadAsync(buffer, 0, buffer.Length, entry.Cts.Token).ConfigureAwait(false)) > 0)
                    {
                        totalRead += read;
                        await target.WriteAsync(buffer, 0, read, entry.Cts.Token).ConfigureAwait(false);

                        DateTime now = DateTime.UtcNow;
                        if ((now - lastUi).TotalMilliseconds >= 100)
                        {
                            double elapsed = Math.Max(0.05, (now - started).TotalSeconds);
                            double speed = totalRead / elapsed;
                            double pct = (totalBytes.HasValue && totalBytes.Value > 0)
                                ? Math.Min(100.0, (totalRead * 100.0) / totalBytes.Value)
                                : 45.0;
                            entry.NotifyProgress(totalRead, totalBytes, speed, pct);
                            if (entry.WaiterCount > 0)
                            {
                                ReportTransfer(true, pct, speed, entry.Label);
                            }
                            lastUi = now;
                        }
                    }
                }
            }
        }

        public static long GetDirectorySizeBytes(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return 0L;
            }
            long total = 0L;
            try
            {
                string[] files = Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly);
                foreach (string file in files)
                {
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        if (info.Exists)
                        {
                            total += info.Length;
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
            return total;
        }

        public static long GetImageCacheSizeBytes()
        {
            return GetDirectorySizeBytes(ImageCacheDir);
        }

        public static long GetVideoCacheSizeBytes()
        {
            return GetDirectorySizeBytes(VideoCacheDir);
        }

        public static long GetPinnedVideosSizeBytes()
        {
            if (string.IsNullOrWhiteSpace(VideoCacheDir) || !Directory.Exists(VideoCacheDir))
            {
                return 0L;
            }
            long total = 0L;
            try
            {
                string[] files = Directory.GetFiles(VideoCacheDir, "*", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    if (IsVideoPathPinned(file))
                    {
                        try
                        {
                            FileInfo info = new FileInfo(file);
                            if (info.Exists)
                            {
                                total += info.Length;
                            }
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return total;
        }

        public static int DeleteOldCachedVideos(int olderThanDays)
        {
            if (olderThanDays <= 0 || string.IsNullOrWhiteSpace(VideoCacheDir) || !Directory.Exists(VideoCacheDir))
            {
                return 0;
            }
            DateTime cutoff = DateTime.UtcNow.AddDays(-olderThanDays);
            int removed = 0;
            try
            {
                string[] files = Directory.GetFiles(VideoCacheDir, "*", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (InFlightVideos.ContainsKey(file) || IsVideoPathPinned(file))
                    {
                        continue;
                    }
                    try
                    {
                        FileInfo fi = new FileInfo(file);
                        if (fi.Exists && fi.LastWriteTimeUtc < cutoff)
                        {
                            if (SafeDeleteFile(file))
                            {
                                removed++;
                            }
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
            return removed;
        }

        public static int ClearDiskCaches()
        {
            return ClearDiskCaches(true);
        }

        public static int ClearDiskCaches(bool keepPinned)
        {
            int removed = 0;
            removed += DeleteFilesInDir(ImageCacheDir, false);
            removed += DeleteFilesInDir(VideoCacheDir, keepPinned);
            return removed;
        }

        private static int DeleteFilesInDir(string dir, bool skipPinned)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                return 0;
            }
            int removed = 0;
            try
            {
                string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
                foreach (string file in files)
                {
                    if (skipPinned && IsVideoPathPinned(file))
                    {
                        continue;
                    }
                    if (SafeDeleteFile(file))
                    {
                        removed++;
                    }
                }
            }
            catch (Exception)
            {
            }
            return removed;
        }

        public static int CleanupTempFiles(string downloadFolder)
        {
            int removed = 0;
            removed += DeleteMatchingFiles(VideoCacheDir, "*.tmp");
            removed += DeleteMatchingFiles(ImageCacheDir, "*.tmp");
            if (!string.IsNullOrWhiteSpace(downloadFolder) && Directory.Exists(downloadFolder))
            {
                removed += DeleteMatchingFiles(downloadFolder, "*.tmp");
                removed += DeleteMatchingFiles(downloadFolder, "*.rorno.part");
            }
            return removed;
        }

        private static int DeleteMatchingFiles(string dir, string pattern)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                return 0;
            }
            int count = 0;
            try
            {
                string[] files = Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly);
                foreach (string file in files)
                {
                    if (SafeDeleteFile(file))
                    {
                        count++;
                    }
                }
            }
            catch (Exception)
            {
            }
            return count;
        }

        public static bool SafeDeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                    return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
            {
                return "0 Б";
            }
            double kb = bytes / 1024.0;
            if (kb < 1024.0)
            {
                return kb.ToString("0") + " КБ";
            }
            double mb = kb / 1024.0;
            if (mb < 1024.0)
            {
                return mb.ToString("0.0") + " МБ";
            }
            double gb = mb / 1024.0;
            return gb.ToString("0.00") + " ГБ";
        }

        public static string GetDiskFreeSpaceText(string folder)
        {
            try
            {
                string root = string.Empty;
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    root = Path.GetPathRoot(folder);
                }
                if (string.IsNullOrWhiteSpace(root))
                {
                    root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                }
                DriveInfo drive = new DriveInfo(root);
                if (drive.IsReady)
                {
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    double totalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    return "Свободно: " + freeGb.ToString("0.0") + " / " + totalGb.ToString("0") + " ГБ (" + drive.Name.TrimEnd('\\') + ")";
                }
            }
            catch (Exception)
            {
            }
            return "Диск: —";
        }

        public static Color ExtractDominantColor(string source)
        {
            Color fallback = Color.FromRgb(255, 107, 0);
            if (string.IsNullOrWhiteSpace(source))
            {
                return fallback;
            }
            try
            {
                string path = source;
                if (!File.Exists(path))
                {
                    string cached = GetImageCachePath(source, 360);
                    if (File.Exists(cached))
                    {
                        path = cached;
                    }
                    else
                    {
                        string cached320 = GetImageCachePath(source, 320);
                        if (File.Exists(cached320))
                        {
                            path = cached320;
                        }
                        else
                        {
                            string cached640 = GetImageCachePath(source, 640);
                            if (File.Exists(cached640))
                            {
                                path = cached640;
                            }
                            else
                            {
                                return fallback;
                            }
                        }
                    }
                }

                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.DecodePixelWidth = 16;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();
                bmp.Freeze();

                FormatConvertedBitmap converted = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
                int w = converted.PixelWidth;
                int h = converted.PixelHeight;
                if (w <= 0 || h <= 0)
                {
                    return fallback;
                }
                int stride = w * 4;
                byte[] pixels = new byte[stride * h];
                converted.CopyPixels(pixels, stride, 0);

                long sumR = 0;
                long sumG = 0;
                long sumB = 0;
                long count = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];
                    int max = Math.Max(r, Math.Max(g, b));
                    int min = Math.Min(r, Math.Min(g, b));
                    // Weight slightly more saturated pixels so Ambilight feels vivid
                    int weight = 1 + ((max - min) / 32);
                    sumR += r * weight;
                    sumG += g * weight;
                    sumB += b * weight;
                    count += weight;
                }
                if (count == 0)
                {
                    return fallback;
                }
                return Color.FromRgb(
                    (byte)Math.Max(24, Math.Min(235, sumR / count)),
                    (byte)Math.Max(24, Math.Min(235, sumG / count)),
                    (byte)Math.Max(24, Math.Min(235, sumB / count)));
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
