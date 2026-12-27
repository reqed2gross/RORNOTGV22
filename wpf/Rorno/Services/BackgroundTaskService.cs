using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Rorno.Models;

namespace Rorno.Services
{
    public enum BackgroundNotificationLevel
    {
        Info,
        Warning,
        Error
    }

    public sealed class BackgroundNotificationEventArgs : EventArgs
    {
        public string Title { get; private set; }
        public string Message { get; private set; }
        public BackgroundNotificationLevel Level { get; private set; }

        public BackgroundNotificationEventArgs(string title, string message, BackgroundNotificationLevel level)
        {
            Title = title ?? "Rorno";
            Message = message ?? string.Empty;
            Level = level;
        }
    }

    public sealed class BackgroundDownloadJob
    {
        public string Id { get; set; }
        public string Url { get; set; }
        public string TargetPath { get; set; }
        public string DisplayName { get; set; }
        public long BytesDownloaded { get; set; }
        public long TotalBytes { get; set; }
        public bool IsCompleted { get; set; }
        public bool IsFailed { get; set; }
        public string ErrorMessage { get; set; }
    }

    /// <summary>
    /// Runs background downloads (with pause/resume all and KB/s rate limit),
    /// scheduled/size-based cache auto-cleanup, and local file metadata/tag indexing
    /// while the window is minimized to the system tray.
    /// </summary>
    public sealed class BackgroundTaskService : IDisposable
    {
        private static readonly HashSet<string> SupportedMediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp",
            ".mp4", ".webm", ".mkv", ".mov", ".avi"
        };

        private readonly AppSettings _settings;
        private readonly SqliteStorageService _storageService;
        private readonly HttpClient _httpClient;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly ConcurrentQueue<BackgroundDownloadJob> _queue = new ConcurrentQueue<BackgroundDownloadJob>();
        private readonly ConcurrentDictionary<string, DateTime> _indexedFiles = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(true);
        private readonly object _stateLock = new object();

        private Task _downloadWorkerTask;
        private Task _maintenanceWorkerTask;
        private int _activeDownloadsCount;
        private long _currentSpeedBytesPerSec;
        private bool _isAllPaused;
        private bool _hasError;
        private long _lastCacheLimitWarningTicks;
        private bool _disposed;

        public event EventHandler StatusChanged;
        public event EventHandler<BackgroundNotificationEventArgs> NotificationRequested;
        public event EventHandler LocalLibraryIndexed;

        public bool IsAllPaused
        {
            get { return _isAllPaused; }
        }

        public int ActiveDownloadsCount
        {
            get { return Volatile.Read(ref _activeDownloadsCount) + _queue.Count; }
        }

        public long CurrentSpeedBytesPerSec
        {
            get { return Interlocked.Read(ref _currentSpeedBytesPerSec); }
        }

        public bool HasError
        {
            get { return _hasError; }
        }

        public string CurrentSpeedText
        {
            get
            {
                double mbPerSec = CurrentSpeedBytesPerSec / (1024.0 * 1024.0);
                return mbPerSec.ToString("0.0") + " МБ/с";
            }
        }

        public BackgroundTaskService(AppSettings settings, SqliteStorageService storageService)
        {
            _settings = settings;
            _storageService = storageService;
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(15)
            };
        }

        public void Start()
        {
            if (_disposed)
            {
                return;
            }
            if (_downloadWorkerTask == null)
            {
                _downloadWorkerTask = Task.Run(new Func<Task>(DownloadLoopAsync));
            }
            if (_maintenanceWorkerTask == null)
            {
                _maintenanceWorkerTask = Task.Run(new Func<Task>(MaintenanceLoopAsync));
            }
        }

        public void EnqueueDownload(string url, string targetPath, string displayName)
        {
            if (_disposed || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(targetPath))
            {
                return;
            }

            BackgroundDownloadJob job = new BackgroundDownloadJob
            {
                Id = Guid.NewGuid().ToString("N"),
                Url = url,
                TargetPath = targetPath,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? Path.GetFileName(targetPath) : displayName
            };

            _queue.Enqueue(job);
            RaiseStatusChanged();
        }

        public void PauseAll()
        {
            lock (_stateLock)
            {
                _isAllPaused = true;
                _pauseGate.Reset();
            }
            Interlocked.Exchange(ref _currentSpeedBytesPerSec, 0);
            RaiseStatusChanged();
        }

        public void ResumeAll()
        {
            lock (_stateLock)
            {
                _isAllPaused = false;
                _pauseGate.Set();
            }
            RaiseStatusChanged();
        }

        public void TogglePauseAll()
        {
            if (_isAllPaused)
            {
                ResumeAll();
            }
            else
            {
                PauseAll();
            }
        }

        public void ClearErrorState()
        {
            _hasError = false;
            RaiseStatusChanged();
        }

        /// <summary>
        /// Clears disk caches immediately and returns freed bytes.
        /// </summary>
        public long ClearCacheNow(bool keepPinned)
        {
            long before = GetTotalCacheSizeBytes();
            MediaCacheService.ClearDiskCaches(keepPinned);
            if (_settings != null && !string.IsNullOrWhiteSpace(_settings.DownloadFolder))
            {
                MediaCacheService.CleanupTempFiles(_settings.DownloadFolder);
            }
            long after = GetTotalCacheSizeBytes();
            long freed = Math.Max(0, before - after);
            RaiseStatusChanged();
            return freed;
        }

        public static long GetTotalCacheSizeBytes()
        {
            try
            {
                return MediaCacheService.GetImageCacheSizeBytes() + MediaCacheService.GetVideoCacheSizeBytes();
            }
            catch
            {
                return 0;
            }
        }

        public static long GetProcessRamBytes()
        {
            try
            {
                using (Process current = Process.GetCurrentProcess())
                {
                    return current.WorkingSet64;
                }
            }
            catch
            {
                return 0;
            }
        }

        private async Task DownloadLoopAsync()
        {
            CancellationToken token = _cts.Token;
            while (!token.IsCancellationRequested)
            {
                BackgroundDownloadJob job;
                if (!_queue.TryDequeue(out job))
                {
                    try
                    {
                        await Task.Delay(350, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    continue;
                }

                Interlocked.Increment(ref _activeDownloadsCount);
                RaiseStatusChanged();

                try
                {
                    await ExecuteDownloadJobAsync(job, token).ConfigureAwait(false);
                    job.IsCompleted = true;
                    _hasError = false;
                    RaiseNotification(
                        "Загрузка завершена",
                        job.DisplayName,
                        BackgroundNotificationLevel.Info);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    job.IsFailed = true;
                    job.ErrorMessage = ex.Message;
                    _hasError = true;
                    RaiseNotification(
                        "Ошибка загрузки",
                        job.DisplayName + ": " + ex.Message,
                        BackgroundNotificationLevel.Error);
                }
                finally
                {
                    Interlocked.Decrement(ref _activeDownloadsCount);
                    if (ActiveDownloadsCount == 0)
                    {
                        Interlocked.Exchange(ref _currentSpeedBytesPerSec, 0);
                    }
                    RaiseStatusChanged();
                }
            }
        }

        private async Task ExecuteDownloadJobAsync(BackgroundDownloadJob job, CancellationToken token)
        {
            string dir = Path.GetDirectoryName(job.TargetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string partPath = job.TargetPath + ".part";

            using (HttpResponseMessage response = await _httpClient.GetAsync(job.Url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength.HasValue)
                {
                    job.TotalBytes = response.Content.Headers.ContentLength.Value;
                }

                using (Stream remote = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (FileStream local = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                {
                    byte[] buffer = new byte[32768];
                    Stopwatch windowWatch = Stopwatch.StartNew();
                    long bytesInWindow = 0;

                    while (true)
                    {
                        token.ThrowIfCancellationRequested();

                        while (!_pauseGate.IsSet)
                        {
                            token.ThrowIfCancellationRequested();
                            Interlocked.Exchange(ref _currentSpeedBytesPerSec, 0);
                            await Task.Delay(200, token).ConfigureAwait(false);
                        }

                        int read = await remote.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                        if (read <= 0)
                        {
                            break;
                        }

                        await local.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                        job.BytesDownloaded += read;
                        bytesInWindow += read;

                        // Token-bucket speed limiter (KB/s)
                        int limitKbps = _settings != null ? _settings.DownloadSpeedLimitKbps : 0;
                        if (limitKbps > 0)
                        {
                            double maxBytesPerSec = limitKbps * 1024.0;
                            double expectedMs = (bytesInWindow / maxBytesPerSec) * 1000.0;
                            double remainingMs = expectedMs - windowWatch.Elapsed.TotalMilliseconds;
                            if (remainingMs >= 8.0)
                            {
                                await Task.Delay(Math.Min((int)remainingMs, 500), token).ConfigureAwait(false);
                            }
                        }

                        if (windowWatch.ElapsedMilliseconds >= 400)
                        {
                            double sec = Math.Max(0.1, windowWatch.Elapsed.TotalSeconds);
                            long bps = (long)(bytesInWindow / sec);
                            Interlocked.Exchange(ref _currentSpeedBytesPerSec, bps);
                            windowWatch.Restart();
                            bytesInWindow = 0;
                            RaiseStatusChanged();
                        }
                    }
                }
            }

            if (File.Exists(job.TargetPath))
            {
                File.Delete(job.TargetPath);
            }
            File.Move(partPath, job.TargetPath);
        }

        private async Task MaintenanceLoopAsync()
        {
            CancellationToken token = _cts.Token;
            DateTime lastCleanup = DateTime.MinValue;
            DateTime lastIndex = DateTime.MinValue;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    DateTime now = DateTime.UtcNow;

                    // Periodic / size-limit cache cleanup
                    int intervalMinutes = _settings != null && _settings.CacheCleanupIntervalMinutes > 0
                        ? _settings.CacheCleanupIntervalMinutes
                        : 30;

                    long maxCacheBytes = (_settings != null && _settings.MaxVideoCacheMb > 0 ? _settings.MaxVideoCacheMb : 1536L) * 1024L * 1024L;
                    long currentCacheBytes = GetTotalCacheSizeBytes();

                    bool dueBySchedule = (now - lastCleanup).TotalMinutes >= intervalMinutes;
                    bool overLimit = currentCacheBytes >= maxCacheBytes;

                    if (overLimit)
                    {
                        long nowTicks = now.Ticks;
                        long prevTicks = Interlocked.Read(ref _lastCacheLimitWarningTicks);
                        if (new TimeSpan(nowTicks - prevTicks).TotalMinutes >= 15)
                        {
                            Interlocked.Exchange(ref _lastCacheLimitWarningTicks, nowTicks);
                            RaiseNotification(
                                "Лимит кэша достигнут",
                                "Размер кэша: " + MediaCacheService.FormatBytes(currentCacheBytes) + ". Запущена автоочистка.",
                                BackgroundNotificationLevel.Warning);
                        }
                    }

                    if (_settings != null && _settings.AutoCleanupCache && (overLimit || dueBySchedule))
                    {
                        lastCleanup = now;
                        MediaCacheService.DeleteOldCachedVideos(overLimit ? 2 : 14);
                        if (!string.IsNullOrWhiteSpace(_settings.DownloadFolder))
                        {
                            MediaCacheService.CleanupTempFiles(_settings.DownloadFolder);
                        }
                        RaiseStatusChanged();
                    }

                    // Background metadata/tag indexing of new local files every 60 seconds
                    if (_settings != null && _settings.AutoIndexLocalFiles && (now - lastIndex).TotalSeconds >= 60)
                    {
                        lastIndex = now;
                        int added = IndexLocalDownloadFolder();
                        if (added > 0)
                        {
                            EventHandler indexed = LocalLibraryIndexed;
                            if (indexed != null)
                            {
                                indexed(this, EventArgs.Empty);
                            }
                        }
                    }

                    await Task.Delay(TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Keep maintenance loop resilient across transient IO errors
                }
            }
        }

        private int IndexLocalDownloadFolder()
        {
            if (_settings == null || _storageService == null || string.IsNullOrWhiteSpace(_settings.DownloadFolder))
            {
                return 0;
            }
            if (!Directory.Exists(_settings.DownloadFolder))
            {
                return 0;
            }

            int indexedCount = 0;
            string[] files;
            try
            {
                files = Directory.GetFiles(_settings.DownloadFolder, "*.*", SearchOption.AllDirectories);
            }
            catch
            {
                return 0;
            }

            for (int i = 0; i < files.Length; i++)
            {
                if (_cts.IsCancellationRequested)
                {
                    break;
                }

                string path = files[i];
                string ext = Path.GetExtension(path);
                if (!SupportedMediaExtensions.Contains(ext))
                {
                    continue;
                }

                DateTime modifiedUtc;
                FileInfo info;
                try
                {
                    info = new FileInfo(path);
                    modifiedUtc = info.LastWriteTimeUtc;
                }
                catch
                {
                    continue;
                }

                DateTime previous;
                if (_indexedFiles.TryGetValue(path, out previous) && previous == modifiedUtc)
                {
                    continue;
                }

                _indexedFiles[path] = modifiedUtc;

                // Infer lightweight tags from filename and folder name for local indexing
                string baseName = Path.GetFileNameWithoutExtension(path);
                string parentName = Path.GetFileName(Path.GetDirectoryName(path) ?? string.Empty);
                string normalizedTags = BuildInferredTags(baseName, parentName, ext);

                // Deterministic local negative ID so local files never collide with remote post IDs
                long localId = -Math.Abs((long)path.ToLowerInvariant().GetHashCode());
                if (localId == 0)
                {
                    localId = -1;
                }

                string lowerExt = (ext ?? string.Empty).TrimStart('.').ToLowerInvariant();
                bool isVideo = lowerExt == "mp4" || lowerExt == "webm" || lowerExt == "mkv" || lowerExt == "mov" || lowerExt == "avi";

                PostItem item = new PostItem
                {
                    Id = localId,
                    Tags = normalizedTags,
                    LocalPath = path,
                    IsVideo = isVideo,
                    IsDownloaded = true,
                    FileSizeBytes = info.Length,
                    Owner = "local"
                };

                try
                {
                    _storageService.SaveDownloadedPost(item);
                    indexedCount++;
                }
                catch
                {
                    // Skip locked/unreadable rows without breaking scan
                }
            }

            return indexedCount;
        }

        private static string BuildInferredTags(string baseName, string parentName, string ext)
        {
            List<string> tags = new List<string> { "local" };
            string lowerExt = (ext ?? string.Empty).TrimStart('.').ToLowerInvariant();
            if (lowerExt == "mp4" || lowerExt == "webm" || lowerExt == "mkv" || lowerExt == "mov" || lowerExt == "avi")
            {
                tags.Add("video");
            }
            if (!string.IsNullOrWhiteSpace(parentName) && !string.Equals(parentName, "Rorno", StringComparison.OrdinalIgnoreCase))
            {
                tags.Add(SanitizeTag(parentName));
            }
            if (!string.IsNullOrWhiteSpace(baseName))
            {
                string[] tokens = baseName.Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < tokens.Length && tags.Count < 16; i++)
                {
                    string clean = SanitizeTag(tokens[i]);
                    if (clean.Length >= 2 && !tags.Contains(clean))
                    {
                        tags.Add(clean);
                    }
                }
            }
            return string.Join(" ", tags);
        }

        private static string SanitizeTag(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }
            return value.Trim().ToLowerInvariant();
        }

        private void RaiseStatusChanged()
        {
            EventHandler handler = StatusChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RaiseNotification(string title, string message, BackgroundNotificationLevel level)
        {
            if (_settings != null && !_settings.TrayBalloonNotifications)
            {
                return;
            }
            EventHandler<BackgroundNotificationEventArgs> handler = NotificationRequested;
            if (handler != null)
            {
                handler(this, new BackgroundNotificationEventArgs(title, message, level));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _cts.Cancel();
            _pauseGate.Set();

            try
            {
                Task[] tasks = new Task[]
                {
                    _downloadWorkerTask ?? Task.CompletedTask,
                    _maintenanceWorkerTask ?? Task.CompletedTask
                };
                Task.WaitAll(tasks, 1500);
            }
            catch
            {
            }

            _httpClient.Dispose();
            _pauseGate.Dispose();
            _cts.Dispose();
        }
    }
}
