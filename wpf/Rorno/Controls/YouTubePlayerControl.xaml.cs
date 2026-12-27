using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.Controls
{
    public partial class YouTubePlayerControl : UserControl
    {
        private const int SeekStepSeconds = 5;
        private const double PreviewWidth = 192.0;
        private const double PreviewHeight = 108.0;
        private const int EqBandCount = 12;
        private const double EqBarMaxHeight = 24.0;

        public static readonly DependencyProperty SourceUrlProperty =
            DependencyProperty.Register(
                "SourceUrl",
                typeof(string),
                typeof(YouTubePlayerControl),
                new PropertyMetadata(string.Empty, OnSourceUrlChanged));

        public static readonly DependencyProperty MediaTitleProperty =
            DependencyProperty.Register(
                "MediaTitle",
                typeof(string),
                typeof(YouTubePlayerControl),
                new PropertyMetadata("Медиаплеер готов", OnMediaTitleChanged));

        public static readonly DependencyProperty AutoPlayProperty =
            DependencyProperty.Register(
                "AutoPlay",
                typeof(bool),
                typeof(YouTubePlayerControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty PosterUrlProperty =
            DependencyProperty.Register(
                "PosterUrl",
                typeof(string),
                typeof(YouTubePlayerControl),
                new PropertyMetadata(string.Empty, OnPosterUrlChanged));

        private readonly DispatcherTimer _progressTimer;
        private readonly DispatcherTimer _previewThrottleTimer;
        private readonly DispatcherTimer _seekBackHideTimer;
        private readonly DispatcherTimer _seekForwardHideTimer;

        private MediaPlayer _previewPlayer;
        private readonly VideoDrawing _previewDrawing;
        private readonly DrawingImage _previewDrawingImage;
        private CancellationTokenSource _downloadCts;

        private bool _isPlaying;
        private bool _isMuted;
        private bool _isUpdatingSeek;
        private bool _isDraggingSeek;
        private bool _isPreviewMediaOpened;
        private bool _previewHasSource;
        private bool _isHoveringTimeline;
        private bool _isStreamingFallbackTried;
        private bool _isDirectStreamActive;
        private Uri _activeRemoteUri;
        private Uri _pendingPreviewUri;
        private Uri _pendingOpenUri;
        private bool _pendingAutoPlay;
        private int _openRequestGen;
        private string _currentMediaPath = string.Empty;
        private TimeSpan _pendingPreviewPosition;
        private readonly Random _eqRandom = new Random();
        private readonly Stopwatch _eqClock = new Stopwatch();
        private readonly ScaleTransform[] _eqBarScales = new ScaleTransform[EqBandCount];
        private readonly TranslateTransform[] _eqPeakTransforms = new TranslateTransform[EqBandCount];
        private readonly double[] _eqLevel = new double[EqBandCount];
        private readonly double[] _eqRawTarget = new double[EqBandCount];
        private readonly double[] _eqTarget = new double[EqBandCount];
        private readonly double[] _eqPeak = new double[EqBandCount];
        private readonly double[] _eqPeakVel = new double[EqBandCount];
        private readonly double[] _eqPeakHold = new double[EqBandCount];
        private readonly double[] _wasapiBands = new double[EqBandCount];
        private readonly WasapiSpectrumService _wasapiSpectrum = new WasapiSpectrumService();
        private double _eqLastElapsed;
        private double _eqNextImpulseTime;
        private double _eqImpulseStrength;
        private double _eqOpacity;
        private bool _eqShouldBeActive;
        private bool _eqRenderingSubscribed;
        private bool _isSyncingQuality;
        private VideoStreamQuality _selectedVideoQuality = VideoStreamQuality.P1080;

        public bool EnableDirectMp4Streaming { get; set; }
        public bool AutoPlayNext { get; set; }
        public double InitialPositionSeconds { get; set; }
        public string CurrentMediaPath { get { return _currentMediaPath; } }
        public bool IsMuted { get { return _isMuted; } }
        public bool IsPlaying { get { return _isPlaying; } }
        public VideoStreamQuality SelectedVideoQuality { get { return _selectedVideoQuality; } }

        public event Action PipRequested;
        public event Action<double> PlaybackProgressChanged;
        public event Action<VideoStreamQuality> VideoQualityChanged;
        public event Action MediaEndedAutoAdvance;

        private int _seekBackAccumulated;
        private int _seekForwardAccumulated;
        private int _seekBackAnimGen;
        private int _seekForwardAnimGen;

        public string SourceUrl
        {
            get { return (string)GetValue(SourceUrlProperty); }
            set { SetValue(SourceUrlProperty, value); }
        }

        public string MediaTitle
        {
            get { return (string)GetValue(MediaTitleProperty); }
            set { SetValue(MediaTitleProperty, value); }
        }

        public bool AutoPlay
        {
            get { return (bool)GetValue(AutoPlayProperty); }
            set { SetValue(AutoPlayProperty, value); }
        }

        public string PosterUrl
        {
            get { return (string)GetValue(PosterUrlProperty); }
            set { SetValue(PosterUrlProperty, value); }
        }

        public YouTubePlayerControl()
        {
            InitializeComponent();

            _progressTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(160)
            };
            _progressTimer.Tick += ProgressTimer_Tick;
            EnableDirectMp4Streaming = true;

            // Throttle background decoder seeks to 70 ms so fast mouse sweeps keep UI smooth
            _previewThrottleTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(70)
            };
            _previewThrottleTimer.Tick += PreviewThrottleTimer_Tick;

            _seekBackHideTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(700)
            };
            _seekBackHideTimer.Tick += SeekBackHideTimer_Tick;

            _seekForwardHideTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(700)
            };
            _seekForwardHideTimer.Tick += SeekForwardHideTimer_Tick;

            _previewDrawing = new VideoDrawing
            {
                Rect = new Rect(0.0, 0.0, PreviewWidth, PreviewHeight)
            };
            _previewDrawingImage = new DrawingImage(_previewDrawing);
            PreviewImage.Source = _previewDrawingImage;

            // Attach with handledEventsToo=true so WPF Slider's internal Thumb never swallows mouse-up
            SeekSlider.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonDown), true);
            SeekSlider.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonUp), true);
            SeekSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(SeekSlider_DragStarted), true);
            SeekSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(SeekSlider_DragCompleted), true);

            InitializeEqVisualizer();
            SetSelectedVideoQuality(_selectedVideoQuality);
            UpdateVolumeLabel();
        }

        private void ResetPreviewPlayer()
        {
            _isPreviewMediaOpened = false;
            if (_previewPlayer != null)
            {
                MediaPlayer old = _previewPlayer;
                _previewPlayer = null;
                old.MediaOpened -= PreviewPlayer_MediaOpened;
                old.MediaFailed -= PreviewPlayer_MediaFailed;
                if (_previewDrawing != null)
                {
                    _previewDrawing.Player = null;
                }
                if (_previewHasSource)
                {
                    try
                    {
                        old.Stop();
                    }
                    catch (Exception)
                    {
                    }
                    try
                    {
                        old.Close();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            _previewHasSource = false;
        }

        private void OpenPreviewPlayer(Uri uri)
        {
            ResetPreviewPlayer();
            ApplyPosterPreviewFallback();

            // WPF MediaPlayerState.OpenMedia can throw NullReferenceException in .NET 4.7.2
            // when opening a duplicate background stream for remote HTTP/HTTPS URLs.
            // Use live VideoDrawing frame scrubbing for local files and poster + timecode for streams.
            if (uri == null || !uri.IsAbsoluteUri || !uri.IsFile)
            {
                return;
            }
            string localPath;
            try
            {
                localPath = uri.LocalPath;
            }
            catch (Exception)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
            {
                return;
            }

            try
            {
                MediaPlayer player = new MediaPlayer();
                player.MediaOpened += PreviewPlayer_MediaOpened;
                player.MediaFailed += PreviewPlayer_MediaFailed;
                _previewPlayer = player;
                _previewDrawing.Player = player;
                _previewHasSource = true;

                // Call Open before setting ScrubbingEnabled/IsMuted to avoid MediaPlayerState NRE
                player.Open(uri);
                player.IsMuted = true;
                player.Volume = 0.0;
                player.ScrubbingEnabled = true;
                player.Pause();
            }
            catch (Exception)
            {
                ResetPreviewPlayer();
                ApplyPosterPreviewFallback();
            }
        }

        private void ApplyPosterPreviewFallback()
        {
            if (PreviewImage == null)
            {
                return;
            }
            if (_isPreviewMediaOpened)
            {
                PreviewImage.Source = _previewDrawingImage;
                return;
            }
            string poster = PosterUrl;
            if (!string.IsNullOrWhiteSpace(poster))
            {
                try
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(poster, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.Default;
                    bmp.EndInit();
                    PreviewImage.Source = bmp;
                    return;
                }
                catch (Exception)
                {
                }
            }
            PreviewImage.Source = _previewDrawingImage;
        }

        private static void OnPosterUrlChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            YouTubePlayerControl control = d as YouTubePlayerControl;
            if (control != null && !control._isPreviewMediaOpened)
            {
                control.ApplyPosterPreviewFallback();
            }
        }

        private static void OnSourceUrlChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            YouTubePlayerControl control = d as YouTubePlayerControl;
            if (control != null)
            {
                control.LoadMedia(e.NewValue as string);
            }
        }

        private static void OnMediaTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            YouTubePlayerControl control = d as YouTubePlayerControl;
            if (control != null && control.TitleText != null)
            {
                control.TitleText.Text = (e.NewValue as string) ?? "Медиаплеер готов";
            }
        }

        private void Control_Loaded(object sender, RoutedEventArgs e)
        {
            if (PreviewImage != null && PreviewImage.Source == null)
            {
                PreviewImage.Source = _previewDrawingImage;
            }
            if (_pendingOpenUri != null)
            {
                Uri pending = _pendingOpenUri;
                bool autoPlay = _pendingAutoPlay;
                _pendingOpenUri = null;
                _pendingAutoPlay = false;
                OpenLocalMediaUriCore(pending, autoPlay, ++_openRequestGen);
            }
            else if (!string.IsNullOrWhiteSpace(SourceUrl) && PlayerElement != null && PlayerElement.Source == null)
            {
                LoadMedia(SourceUrl);
            }
        }

        private void Control_Unloaded(object sender, RoutedEventArgs e)
        {
            _openRequestGen++;
            _pendingOpenUri = null;
            _pendingAutoPlay = false;
            _progressTimer.Stop();
            _previewThrottleTimer.Stop();
            _seekBackHideTimer.Stop();
            _seekForwardHideTimer.Stop();

            HidePreviewCard();
            ResetSeekHudImmediate(SeekBackHud, ref _seekBackAccumulated, ref _seekBackAnimGen);
            ResetSeekHudImmediate(SeekForwardHud, ref _seekForwardAccumulated, ref _seekForwardAnimGen);

            CancelVideoDownload();
            SafeResetPlayerElement(false);
            ResetPreviewPlayer();
            _isPlaying = false;
            StopVisualizerImmediate();
        }

        private void SafeResetPlayerElement(bool clearSource)
        {
            if (PlayerElement == null)
            {
                return;
            }
            try
            {
                PlayerElement.Stop();
            }
            catch (Exception)
            {
            }
            if (clearSource)
            {
                try
                {
                    PlayerElement.Source = null;
                }
                catch (Exception)
                {
                }
            }
        }

        private void CancelVideoDownload()
        {
            if (_downloadCts != null)
            {
                CancellationTokenSource cts = _downloadCts;
                _downloadCts = null;
                try
                {
                    cts.Cancel();
                }
                catch (Exception)
                {
                }
                cts.Dispose();
            }
        }

        private void Control_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (IsTextInputFocused())
            {
                return;
            }

            if (PlayerElement.Source == null)
            {
                return;
            }

            // Allow Shift+Left / Shift+Right to bubble up to MainWindow for prev/next post navigation
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                return;
            }

            if (e.Key == Key.Left)
            {
                SeekRelative(-SeekStepSeconds);
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                SeekRelative(SeekStepSeconds);
                e.Handled = true;
            }
            else if (e.Key == Key.Space)
            {
                TogglePlayPause();
                e.Handled = true;
            }
            else if (e.Key == Key.M)
            {
                ToggleMute();
                e.Handled = true;
            }
        }

        private static bool IsTextInputFocused()
        {
            IInputElement focused = Keyboard.FocusedElement;
            if (focused is TextBoxBase || focused is PasswordBox)
            {
                return true;
            }
            ComboBox combo = focused as ComboBox;
            if (combo != null && combo.IsEditable)
            {
                return true;
            }
            return false;
        }

        public void LoadMedia(string url)
        {
            CancelVideoDownload();
            _progressTimer.Stop();
            _previewThrottleTimer.Stop();
            HidePreviewCard();
            ResetSeekHudImmediate(SeekBackHud, ref _seekBackAccumulated, ref _seekBackAnimGen);
            ResetSeekHudImmediate(SeekForwardHud, ref _seekForwardAccumulated, ref _seekForwardAnimGen);

            _isPlaying = false;
            _isPreviewMediaOpened = false;
            PlayPauseBtn.Content = "Играть";
            TimeDisplayText.Text = "00:00 / 00:00";

            if (string.IsNullOrWhiteSpace(url))
            {
                _openRequestGen++;
                _pendingOpenUri = null;
                _pendingAutoPlay = false;
                SafeResetPlayerElement(true);
                ResetPreviewPlayer();
                if (NoAudioBadge != null)
                {
                    NoAudioBadge.Visibility = Visibility.Collapsed;
                }
                _isDraggingSeek = false;
                _isUpdatingSeek = true;
                SeekSlider.Value = 0;
                SeekSlider.Maximum = 100;
                _isUpdatingSeek = false;
                if (BufferPosterImage != null)
                {
                    BufferPosterImage.Visibility = Visibility.Collapsed;
                }
                HideBufferUi();
                StopVisualizerImmediate();
                _pendingPreviewUri = null;
                _activeRemoteUri = null;
                _isDirectStreamActive = false;
                _isStreamingFallbackTried = false;
                _currentMediaPath = string.Empty;
                PlaceholderPanel.Visibility = Visibility.Visible;
                StatusText.Text = "Выберите видеофайл для локального воспроизведения.";
                return;
            }

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                PlaceholderPanel.Visibility = Visibility.Visible;
                StatusText.Text = "Неверный адрес медиафайла.";
                return;
            }

            _isStreamingFallbackTried = false;
            _activeRemoteUri = null;
            _isDirectStreamActive = false;

            if (uri.IsFile)
            {
                OpenLocalMediaUri(uri);
                return;
            }

            if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                // 1. Instant hit if already cached by prefetch or earlier view!
                string cachedLocal = MediaCacheService.GetLocalVideoPathIfCached(url);
                if (!string.IsNullOrEmpty(cachedLocal))
                {
                    OpenLocalMediaUri(new Uri(cachedLocal, UriKind.Absolute));
                    return;
                }

                _activeRemoteUri = uri;
                // 2. Direct MP4 streaming only for plain HTTP: .NET Framework 4.7.2 MediaElement
                // throws NullReferenceException inside MediaPlayerState.OpenMedia on https:// URIs
                // for non-ClickOnce desktop apps (SecurityHelper.ExtractUriForClickOnceDeployedApp() == null).
                string pathLower = uri.AbsolutePath.ToLowerInvariant();
                bool isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
                if (!isHttps && EnableDirectMp4Streaming && pathLower.EndsWith(".mp4", StringComparison.Ordinal))
                {
                    _isDirectStreamActive = true;
                    _currentMediaPath = url;
                    ShowBufferPoster();
                    OpenLocalMediaUri(uri);
                    return;
                }

                StartDownloadAndPlayAsync(uri);
                return;
            }

            OpenLocalMediaUri(uri);
        }

        private void ShowBufferPoster()
        {
            if (BufferPosterImage == null)
            {
                return;
            }
            string poster = PosterUrl;
            if (!string.IsNullOrWhiteSpace(poster))
            {
                try
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(poster, UriKind.Absolute);
                    bmp.DecodePixelWidth = 640;
                    bmp.CacheOption = BitmapCacheOption.OnDemand;
                    bmp.EndInit();
                    BufferPosterImage.Source = bmp;
                    BufferPosterImage.Visibility = Visibility.Visible;
                }
                catch (Exception)
                {
                    BufferPosterImage.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                BufferPosterImage.Visibility = Visibility.Collapsed;
            }
        }

        private async void StartDownloadAndPlayAsync(Uri remoteUri)
        {
            CancellationTokenSource cts = new CancellationTokenSource();
            _downloadCts = cts;
            CancellationToken token = cts.Token;

            _isDirectStreamActive = false;
            _openRequestGen++;
            _pendingOpenUri = null;
            _pendingAutoPlay = false;
            SafeResetPlayerElement(true);
            ResetPreviewPlayer();
            ApplyPosterPreviewFallback();
            ShowBufferPoster();

            PlaceholderPanel.Visibility = Visibility.Visible;
            StatusText.Text = "Буферизация видео...";
            if (BufferProgressBar != null)
            {
                BufferProgressBar.IsIndeterminate = true;
                BufferProgressBar.Value = 0;
                BufferProgressBar.Visibility = Visibility.Visible;
            }
            if (BufferMetaText != null)
            {
                int streams = MediaCacheService.ActiveParallelSegments;
                string turboPrefix = MediaCacheService.IsTurboStreamEnabled ? "TURBO · " : string.Empty;
                BufferMetaText.Text = turboPrefix + (streams > 1
                    ? (streams + " потока · быстрая буферизация")
                    : "1 поток · эконом-режим");
                BufferMetaText.Visibility = Visibility.Visible;
            }

            try
            {
                string cachedPath = await DownloadVideoToCacheAsync(remoteUri, token);
                if (token.IsCancellationRequested || !ReferenceEquals(_downloadCts, cts))
                {
                    return;
                }
                if (string.IsNullOrWhiteSpace(cachedPath) || !File.Exists(cachedPath))
                {
                    HideBufferUi();
                    StatusText.Text = "Не удалось загрузить видео.";
                    return;
                }
                HideBufferUi();
                OpenLocalMediaUri(new Uri(cachedPath, UriKind.Absolute));
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    HideBufferUi();
                    PlaceholderPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Ошибка загрузки видео: " + ex.Message;
                }
            }
            finally
            {
                MediaCacheService.ReportTransfer(false, 0.0, 0.0, string.Empty);
                if (ReferenceEquals(_downloadCts, cts))
                {
                    _downloadCts = null;
                }
                cts.Dispose();
            }
        }

        private void HideBufferUi()
        {
            if (BufferProgressBar != null)
            {
                BufferProgressBar.IsIndeterminate = false;
                BufferProgressBar.Value = 0;
                BufferProgressBar.Visibility = Visibility.Collapsed;
            }
            if (BufferMetaText != null)
            {
                BufferMetaText.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<string> DownloadVideoToCacheAsync(Uri remoteUri, CancellationToken token)
        {
            string cachedPath = await MediaCacheService.DownloadVideoWithProgressAsync(
                remoteUri,
                MediaTitle,
                token,
                progress =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (token.IsCancellationRequested || StatusText == null)
                        {
                            return;
                        }
                        string speedText = MediaCacheService.FormatSpeed(progress.BytesPerSecond);
                        string speedSuffix = string.IsNullOrEmpty(speedText) ? string.Empty : " · " + speedText;
                        string etaSuffix = string.Empty;
                        if (progress.EtaSeconds.HasValue && progress.EtaSeconds.Value >= 0.5 && progress.EtaSeconds.Value < 3600.0)
                        {
                            int secs = (int)Math.Ceiling(progress.EtaSeconds.Value);
                            etaSuffix = secs >= 60
                                ? (" · ~" + (secs / 60) + " мин " + (secs % 60) + " с")
                                : (" · ~" + secs + " с");
                        }

                        if (progress.TotalBytes.HasValue && progress.TotalBytes.Value > 0)
                        {
                            if (BufferProgressBar != null)
                            {
                                BufferProgressBar.IsIndeterminate = false;
                                BufferProgressBar.Value = Math.Max(0.0, Math.Min(100.0, progress.ProgressPercent));
                                BufferProgressBar.Visibility = Visibility.Visible;
                            }
                            StatusText.Text = "Буферизация " + progress.ProgressPercent.ToString("0") + "% · " +
                                              MediaCacheService.FormatBytes(progress.DownloadedBytes) + " / " +
                                              MediaCacheService.FormatBytes(progress.TotalBytes.Value);
                            if (BufferMetaText != null)
                            {
                                int streams = MediaCacheService.ActiveParallelSegments;
                                string turboPrefix = MediaCacheService.IsTurboStreamEnabled ? "TURBO · " : string.Empty;
                                BufferMetaText.Text = turboPrefix + (streams > 1 ? (streams + " потока") : "1 поток") + speedSuffix + etaSuffix;
                                BufferMetaText.Visibility = Visibility.Visible;
                            }
                        }
                        else if (progress.DownloadedBytes > 0)
                        {
                            if (BufferProgressBar != null)
                            {
                                BufferProgressBar.IsIndeterminate = true;
                                BufferProgressBar.Visibility = Visibility.Visible;
                            }
                            StatusText.Text = "Буферизация " + MediaCacheService.FormatBytes(progress.DownloadedBytes);
                            if (BufferMetaText != null)
                            {
                                int streams = MediaCacheService.ActiveParallelSegments;
                                string turboPrefix = MediaCacheService.IsTurboStreamEnabled ? "TURBO · " : string.Empty;
                                BufferMetaText.Text = turboPrefix + (streams > 1 ? (streams + " потока") : "1 поток") + speedSuffix;
                                BufferMetaText.Visibility = Visibility.Visible;
                            }
                        }
                        else
                        {
                            StatusText.Text = "Буферизация видео...";
                        }
                    }));
                });
            return cachedPath;
        }

        private void OpenLocalMediaUri(Uri uri)
        {
            if (uri == null || PlayerElement == null)
            {
                return;
            }

            if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                StartDownloadAndPlayAsync(uri);
                return;
            }

            if (uri.IsFile && !File.Exists(uri.LocalPath))
            {
                if (PlaceholderPanel != null)
                {
                    PlaceholderPanel.Visibility = Visibility.Visible;
                }
                if (StatusText != null)
                {
                    StatusText.Text = "Локальный видеофайл не найден.";
                }
                return;
            }

            int gen = ++_openRequestGen;
            if (NoAudioBadge != null)
            {
                NoAudioBadge.Visibility = Visibility.Collapsed;
            }
            _isDraggingSeek = false;
            _currentMediaPath = uri.IsFile ? uri.LocalPath : uri.AbsoluteUri;
            // Defer timeline preview decoder until main MediaOpened so video starts playing faster!
            _pendingPreviewUri = uri.IsFile ? uri : null;
            if (BufferPosterImage != null)
            {
                BufferPosterImage.Visibility = Visibility.Collapsed;
            }
            HideBufferUi();
            if (PlaceholderPanel != null)
            {
                PlaceholderPanel.Visibility = Visibility.Collapsed;
            }
            if (StatusText != null)
            {
                StatusText.Text = string.Empty;
            }

            if (!PlayerElement.IsLoaded)
            {
                _pendingOpenUri = uri;
                _pendingAutoPlay = AutoPlay;
                return;
            }

            _pendingOpenUri = null;
            _pendingAutoPlay = false;
            bool autoPlay = AutoPlay;
            Dispatcher.BeginInvoke(
                new Action(() => OpenLocalMediaUriCore(uri, autoPlay, gen)),
                DispatcherPriority.Loaded);
        }

        private void OpenLocalMediaUriCore(Uri uri, bool autoPlay, int gen)
        {
            if (gen != _openRequestGen || uri == null || PlayerElement == null)
            {
                return;
            }
            if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                StartDownloadAndPlayAsync(uri);
                return;
            }
            if (!PlayerElement.IsLoaded || PresentationSource.FromVisual(PlayerElement) == null)
            {
                _pendingOpenUri = uri;
                _pendingAutoPlay = autoPlay;
                return;
            }
            try
            {
                SafeResetPlayerElement(false);
                PlayerElement.Source = uri;
                ApplyAudioState();

                if (autoPlay)
                {
                    Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            if (gen == _openRequestGen && PlayerElement != null && PlayerElement.Source == uri)
                            {
                                Play();
                            }
                        }),
                        DispatcherPriority.Render);
                }
                UpdateTechInfoText();
            }
            catch (Exception ex)
            {
                _isPlaying = false;
                if (PlayPauseBtn != null)
                {
                    PlayPauseBtn.Content = "Играть";
                }
                if (PlaceholderPanel != null)
                {
                    PlaceholderPanel.Visibility = Visibility.Visible;
                }
                if (StatusText != null)
                {
                    StatusText.Text = "Ошибка воспроизведения: " + ex.Message;
                }
            }
        }

        public void SetDefaultVolume(double volume)
        {
            if (VolumeSlider != null)
            {
                VolumeSlider.Value = Math.Max(0.0, Math.Min(1.0, volume));
            }
            ApplyAudioState();
        }

        public double GetCurrentPositionSeconds()
        {
            try
            {
                if (PlayerElement != null && PlayerElement.Source != null && PlayerElement.NaturalDuration.HasTimeSpan)
                {
                    double pos = PlayerElement.Position.TotalSeconds;
                    double dur = PlayerElement.NaturalDuration.TimeSpan.TotalSeconds;
                    if (pos > 1.0 && pos < dur - 2.0)
                    {
                        return pos;
                    }
                }
            }
            catch (Exception)
            {
            }
            return 0.0;
        }

        public void PauseAndMuteForDeactivate()
        {
            if (_isPlaying)
            {
                Pause();
            }
            _isMuted = true;
            ApplyAudioState();
        }

        public void ToggleTechInfo()
        {
            if (TechInfoBadge == null)
            {
                return;
            }
            bool show = TechInfoBadge.Visibility != Visibility.Visible;
            TechInfoBadge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show)
            {
                UpdateTechInfoText();
            }
        }

        private void UpdateTechInfoText()
        {
            if (TechInfoText == null || PlayerElement == null)
            {
                return;
            }
            int w = PlayerElement.NaturalVideoWidth;
            int h = PlayerElement.NaturalVideoHeight;
            string res = (w > 0 && h > 0) ? (w + "×" + h) : "—";
            string audio = PlayerElement.HasAudio ? "Да" : "Нет";
            string mode = _isDirectStreamActive ? "Прямой поток (MP4)" : "Локальный файл / кэш";
            string sizeText = "—";
            try
            {
                if (!string.IsNullOrWhiteSpace(_currentMediaPath) && File.Exists(_currentMediaPath))
                {
                    sizeText = MediaCacheService.FormatBytes(new FileInfo(_currentMediaPath).Length);
                }
            }
            catch (Exception)
            {
            }
            TechInfoText.Text =
                "Разрешение: " + res + "\n" +
                "Аудиодорожка: " + audio + "\n" +
                "Размер: " + sizeText + "\n" +
                "Режим: " + mode + "\n" +
                "Буфер: " + Math.Round(PlayerElement.BufferingProgress * 100.0) + "%";
        }

        private void InfoBtn_Click(object sender, RoutedEventArgs e)
        {
            ToggleTechInfo();
        }

        private void PipBtn_Click(object sender, RoutedEventArgs e)
        {
            Action handler = PipRequested;
            if (handler != null)
            {
                handler();
            }
        }

        private void ApplyAudioState()
        {
            if (PlayerElement == null || VolumeSlider == null)
            {
                return;
            }
            double vol = Math.Max(0.0, Math.Min(1.0, VolumeSlider.Value));
            PlayerElement.IsMuted = _isMuted;
            PlayerElement.Volume = _isMuted ? 0.0 : vol;
            UpdateVolumeLabel();
            UpdateVisualizerState();
        }

        private void UpdateVolumeLabel()
        {
            if (MuteBtn == null || VolumeSlider == null)
            {
                return;
            }
            int pct = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, VolumeSlider.Value)) * 100.0);
            MuteBtn.Content = (_isMuted || pct == 0) ? "Без звука" : "Звук " + pct + "%";
        }

        public void AdjustVolume(double delta)
        {
            if (VolumeSlider == null)
            {
                return;
            }
            double next = Math.Max(0.0, Math.Min(1.0, VolumeSlider.Value + delta));
            VolumeSlider.Value = next;
            if (next > 0.0)
            {
                _isMuted = false;
            }
            ApplyAudioState();
        }

        public void Play()
        {
            if (PlayerElement == null || PlayerElement.Source == null)
            {
                return;
            }
            if (!PlayerElement.IsLoaded)
            {
                _pendingOpenUri = PlayerElement.Source;
                _pendingAutoPlay = true;
                return;
            }
            try
            {
                ApplyAudioState();
                PlayerElement.Play();
                ApplyAudioState();
                _progressTimer.Start();
                _isPlaying = true;
                if (PlayPauseBtn != null)
                {
                    PlayPauseBtn.Content = "Пауза";
                }
                if (PlaceholderPanel != null)
                {
                    PlaceholderPanel.Visibility = Visibility.Collapsed;
                }
                UpdateVisualizerState();
            }
            catch (Exception ex)
            {
                _progressTimer.Stop();
                _isPlaying = false;
                UpdateVisualizerState();
                if (PlayPauseBtn != null)
                {
                    PlayPauseBtn.Content = "Играть";
                }
                if (PlaceholderPanel != null)
                {
                    PlaceholderPanel.Visibility = Visibility.Visible;
                }
                if (StatusText != null)
                {
                    StatusText.Text = "Ошибка воспроизведения: " + ex.Message;
                }
            }
        }

        public void Pause()
        {
            try
            {
                if (PlayerElement != null)
                {
                    PlayerElement.Pause();
                }
            }
            catch (Exception)
            {
            }
            _progressTimer.Stop();
            _isPlaying = false;
            UpdateVisualizerState();
            if (PlayPauseBtn != null)
            {
                PlayPauseBtn.Content = "Играть";
            }
        }

        public void Stop()
        {
            _openRequestGen++;
            _pendingOpenUri = null;
            _pendingAutoPlay = false;
            try
            {
                if (PlayerElement != null)
                {
                    PlayerElement.Stop();
                }
            }
            catch (Exception)
            {
            }
            _progressTimer.Stop();
            _isPlaying = false;
            _isDraggingSeek = false;
            UpdateVisualizerState();
            _isUpdatingSeek = true;
            SeekSlider.Value = 0;
            _isUpdatingSeek = false;
            PlayPauseBtn.Content = "Играть";
            UpdateTimeDisplay(TimeSpan.Zero, GetTotalDuration());
        }

        public void TogglePlayPause()
        {
            if (PlayerElement.Source == null)
            {
                return;
            }
            if (_isPlaying)
            {
                Pause();
            }
            else
            {
                Play();
            }
        }

        public void ToggleMute()
        {
            _isMuted = !_isMuted;
            if (!_isMuted && VolumeSlider != null && VolumeSlider.Value <= 0.01)
            {
                VolumeSlider.Value = 0.7;
            }
            ApplyAudioState();
        }

        public void SeekRelative(int deltaSeconds)
        {
            if (PlayerElement.Source == null || !PlayerElement.NaturalDuration.HasTimeSpan || deltaSeconds == 0)
            {
                return;
            }

            TimeSpan duration = PlayerElement.NaturalDuration.TimeSpan;
            double targetSeconds = PlayerElement.Position.TotalSeconds + deltaSeconds;
            targetSeconds = Math.Max(0.0, Math.Min(duration.TotalSeconds, targetSeconds));
            TimeSpan targetPosition = TimeSpan.FromSeconds(targetSeconds);

            PlayerElement.Position = targetPosition;

            _isUpdatingSeek = true;
            SeekSlider.Value = targetSeconds;
            _isUpdatingSeek = false;
            UpdateTimeDisplay(targetPosition, duration);

            if (deltaSeconds < 0)
            {
                ShowSeekHud(
                    SeekBackHud,
                    SeekBackText,
                    _seekBackHideTimer,
                    ref _seekBackAccumulated,
                    ref _seekBackAnimGen,
                    Math.Abs(deltaSeconds),
                    "-",
                    SeekForwardHud,
                    _seekForwardHideTimer,
                    ref _seekForwardAccumulated,
                    ref _seekForwardAnimGen);
            }
            else
            {
                ShowSeekHud(
                    SeekForwardHud,
                    SeekForwardText,
                    _seekForwardHideTimer,
                    ref _seekForwardAccumulated,
                    ref _seekForwardAnimGen,
                    Math.Abs(deltaSeconds),
                    "+",
                    SeekBackHud,
                    _seekBackHideTimer,
                    ref _seekBackAccumulated,
                    ref _seekBackAnimGen);
            }
        }

        private void ShowSeekHud(
            Border targetHud,
            TextBlock targetText,
            DispatcherTimer targetTimer,
            ref int targetAccumulated,
            ref int targetAnimGen,
            int addedSeconds,
            string sign,
            Border oppositeHud,
            DispatcherTimer oppositeTimer,
            ref int oppositeAccumulated,
            ref int oppositeAnimGen)
        {
            // Hide opposite side immediately when switching seek direction
            oppositeTimer.Stop();
            ResetSeekHudImmediate(oppositeHud, ref oppositeAccumulated, ref oppositeAnimGen);

            // Cancel any pending fade-out animation and keep the HUD fully opaque
            targetAnimGen++;
            targetHud.BeginAnimation(OpacityProperty, null);
            targetHud.Opacity = 1.0;
            targetHud.Visibility = Visibility.Visible;

            targetAccumulated += addedSeconds;
            targetText.Text = sign + targetAccumulated + " сек";

            targetTimer.Stop();
            targetTimer.Start();
        }

        private void SeekBackHideTimer_Tick(object sender, EventArgs e)
        {
            _seekBackHideTimer.Stop();
            StartSeekHudFadeOut(SeekBackHud, ref _seekBackAccumulated, ref _seekBackAnimGen, true);
        }

        private void SeekForwardHideTimer_Tick(object sender, EventArgs e)
        {
            _seekForwardHideTimer.Stop();
            StartSeekHudFadeOut(SeekForwardHud, ref _seekForwardAccumulated, ref _seekForwardAnimGen, false);
        }

        private void StartSeekHudFadeOut(Border hud, ref int accumulated, ref int animGen, bool isBack)
        {
            animGen++;
            int capturedGen = animGen;

            DoubleAnimation fade = new DoubleAnimation
            {
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(250),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            fade.Completed += (s, args) =>
            {
                if (isBack)
                {
                    if (capturedGen != _seekBackAnimGen)
                    {
                        return;
                    }
                    _seekBackAccumulated = 0;
                }
                else
                {
                    if (capturedGen != _seekForwardAnimGen)
                    {
                        return;
                    }
                    _seekForwardAccumulated = 0;
                }
                hud.Visibility = Visibility.Collapsed;
            };
            hud.BeginAnimation(OpacityProperty, fade);
        }

        private static void ResetSeekHudImmediate(Border hud, ref int accumulated, ref int animGen)
        {
            animGen++;
            accumulated = 0;
            if (hud != null)
            {
                hud.BeginAnimation(OpacityProperty, null);
                hud.Opacity = 0.0;
                hud.Visibility = Visibility.Collapsed;
            }
        }

        private void VideoStage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            if (PlayerElement.Source == null)
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                double width = VideoStage.ActualWidth;
                if (width <= 0.0)
                {
                    return;
                }
                double clickX = e.GetPosition(VideoStage).X;
                if (clickX < width / 2.0)
                {
                    SeekRelative(-SeekStepSeconds);
                }
                else
                {
                    SeekRelative(SeekStepSeconds);
                }
                e.Handled = true;
            }
        }

        private void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
        {
            TogglePlayPause();
        }

        private void StopBtn_Click(object sender, RoutedEventArgs e)
        {
            Stop();
        }

        private void MuteBtn_Click(object sender, RoutedEventArgs e)
        {
            ToggleMute();
        }

        private void PlayerElement_MediaOpened(object sender, RoutedEventArgs e)
        {
            ApplyAudioState();
            if (BufferPosterImage != null)
            {
                BufferPosterImage.Visibility = Visibility.Collapsed;
            }
            if (NoAudioBadge != null)
            {
                NoAudioBadge.Visibility = PlayerElement.HasAudio ? Visibility.Collapsed : Visibility.Visible;
            }
            if (PlayerElement.NaturalDuration.HasTimeSpan)
            {
                TimeSpan duration = PlayerElement.NaturalDuration.TimeSpan;
                _isUpdatingSeek = true;
                SeekSlider.Maximum = Math.Max(0.1, duration.TotalSeconds);
                _isUpdatingSeek = false;

                // Resume video from saved timestamp if available
                if (InitialPositionSeconds > 1.0 && InitialPositionSeconds < duration.TotalSeconds - 2.0)
                {
                    PlayerElement.Position = TimeSpan.FromSeconds(InitialPositionSeconds);
                }
                UpdateTimeDisplay(PlayerElement.Position, duration);
            }

            // Now attach lightweight background preview player after main video started smoothly
            if (_pendingPreviewUri != null)
            {
                Uri deferred = _pendingPreviewUri;
                _pendingPreviewUri = null;
                OpenPreviewPlayer(deferred);
            }
            UpdateTechInfoText();
        }

        private void PlayerElement_MediaEnded(object sender, RoutedEventArgs e)
        {
            _progressTimer.Stop();
            _isPlaying = false;
            UpdateVisualizerState();
            PlayPauseBtn.Content = "Играть";
            PlayerElement.Position = TimeSpan.Zero;
            _isUpdatingSeek = true;
            SeekSlider.Value = 0;
            _isUpdatingSeek = false;
            UpdateTimeDisplay(TimeSpan.Zero, GetTotalDuration());

            if (AutoPlayNext)
            {
                Action advance = MediaEndedAutoAdvance;
                if (advance != null)
                {
                    Dispatcher.BeginInvoke(advance, DispatcherPriority.Background);
                }
            }
        }

        private void PlayerElement_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            string errType = e != null && e.ErrorException != null ? e.ErrorException.GetType().Name : "Unknown";
            string errMsg = e != null && e.ErrorException != null ? e.ErrorException.Message : "unknown error";
            string src = PlayerElement != null && PlayerElement.Source != null ? PlayerElement.Source.AbsoluteUri : "(null)";
            Debug.WriteLine("[Player] PlayerElement.MediaFailed type=" + errType + " msg=\"" + errMsg + "\" source=\"" + src + "\"");

            // Automatic fallback from direct MP4 streaming to cache-then-play!
            if (_isDirectStreamActive && !_isStreamingFallbackTried && _activeRemoteUri != null)
            {
                _isStreamingFallbackTried = true;
                _isDirectStreamActive = false;
                StartDownloadAndPlayAsync(_activeRemoteUri);
                return;
            }
            _progressTimer.Stop();
            _isPlaying = false;
            UpdateVisualizerState();
            PlayPauseBtn.Content = "Играть";
            PlaceholderPanel.Visibility = Visibility.Visible;
            StatusText.Text = "Формат не поддерживается системой.";
        }

        private void PreviewPlayer_MediaOpened(object sender, EventArgs e)
        {
            if (_previewPlayer == null || !ReferenceEquals(sender, _previewPlayer))
            {
                return;
            }
            _isPreviewMediaOpened = true;
            if (PreviewImage != null)
            {
                PreviewImage.Source = _previewDrawingImage;
            }
            try
            {
                _previewPlayer.Pause();
                if (_isHoveringTimeline)
                {
                    _previewPlayer.Position = _pendingPreviewPosition;
                }
            }
            catch (Exception)
            {
            }
        }

        private void PreviewPlayer_MediaFailed(object sender, ExceptionEventArgs e)
        {
            if (!ReferenceEquals(sender, _previewPlayer))
            {
                return;
            }
            _isPreviewMediaOpened = false;
            ApplyPosterPreviewFallback();
        }

        private void ProgressTimer_Tick(object sender, EventArgs e)
        {
            if (_isDraggingSeek)
            {
                return;
            }
            if (PlayerElement.NaturalDuration.HasTimeSpan)
            {
                TimeSpan pos = PlayerElement.Position;
                TimeSpan dur = PlayerElement.NaturalDuration.TimeSpan;
                _isUpdatingSeek = true;
                SeekSlider.Value = pos.TotalSeconds;
                _isUpdatingSeek = false;
                UpdateTimeDisplay(pos, dur);

                Action<double> prog = PlaybackProgressChanged;
                if (prog != null && dur.TotalSeconds > 0.1)
                {
                    prog((pos.TotalSeconds * 100.0) / dur.TotalSeconds);
                }
            }

            UpdateVisualizerState();
        }

        private void InitializeEqVisualizer()
        {
            if (EqBarsHost == null)
            {
                return;
            }
            EqBarsHost.Children.Clear();
            SolidColorBrush peakBrush = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255));
            peakBrush.Freeze();

            for (int i = 0; i < EqBandCount; i++)
            {
                Grid slot = new Grid
                {
                    Width = 3.5,
                    Height = EqBarMaxHeight,
                    Margin = new Thickness(1.25, 0.0, 1.25, 0.0),
                    VerticalAlignment = VerticalAlignment.Bottom
                };

                ScaleTransform scale = new ScaleTransform(1.0, 0.08);
                Rectangle bar = new Rectangle
                {
                    Width = 3.5,
                    Height = EqBarMaxHeight,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    RadiusX = 1.5,
                    RadiusY = 1.5,
                    Opacity = 0.92,
                    RenderTransformOrigin = new Point(0.5, 1.0),
                    RenderTransform = scale
                };
                bar.SetResourceReference(Shape.FillProperty, "AccentColor");

                TranslateTransform peakTransform = new TranslateTransform(0.0, -2.0);
                Rectangle peak = new Rectangle
                {
                    Width = 3.5,
                    Height = 2.0,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    RadiusX = 1.0,
                    RadiusY = 1.0,
                    Fill = peakBrush,
                    Opacity = 0.85,
                    RenderTransform = peakTransform
                };

                slot.Children.Add(bar);
                slot.Children.Add(peak);
                EqBarsHost.Children.Add(slot);

                _eqBarScales[i] = scale;
                _eqPeakTransforms[i] = peakTransform;
                _eqLevel[i] = 0.08;
                _eqPeak[i] = 0.08;
                _eqPeakVel[i] = 0.0;
                _eqPeakHold[i] = 0.0;
            }
        }

        private void UpdateVisualizerState()
        {
            if (EqPanel == null || PlayerElement == null || VolumeSlider == null)
            {
                return;
            }
            bool shouldRun = _isPlaying && !_isMuted && PlayerElement.HasAudio && VolumeSlider.Value > 0.02;
            _eqShouldBeActive = shouldRun;

            if (shouldRun)
            {
                EqPanel.Visibility = Visibility.Visible;
                if (!_eqRenderingSubscribed)
                {
                    _wasapiSpectrum.Start();
                    _eqClock.Restart();
                    _eqLastElapsed = 0.0;
                    _eqNextImpulseTime = 0.0;
                    _eqRenderingSubscribed = true;
                    CompositionTarget.Rendering += OnEqRendering;
                }
            }
        }

        private void StopVisualizerImmediate()
        {
            _eqShouldBeActive = false;
            _wasapiSpectrum.Stop();
            if (_eqRenderingSubscribed)
            {
                CompositionTarget.Rendering -= OnEqRendering;
                _eqRenderingSubscribed = false;
            }
            _eqClock.Stop();
            _eqOpacity = 0.0;
            for (int i = 0; i < EqBandCount; i++)
            {
                _eqLevel[i] = 0.08;
                _eqRawTarget[i] = 0.08;
                _eqTarget[i] = 0.08;
                _eqPeak[i] = 0.08;
                _eqPeakVel[i] = 0.0;
                _eqPeakHold[i] = 0.0;
                if (_eqBarScales[i] != null)
                {
                    _eqBarScales[i].ScaleY = 0.08;
                }
                if (_eqPeakTransforms[i] != null)
                {
                    _eqPeakTransforms[i].Y = -2.0;
                }
            }
            if (EqPanel != null)
            {
                EqPanel.Opacity = 0.0;
                EqPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void OnEqRendering(object sender, EventArgs e)
        {
            if (EqPanel == null || !_eqRenderingSubscribed)
            {
                return;
            }

            double now = _eqClock.Elapsed.TotalSeconds;
            double dt = now - _eqLastElapsed;
            if (dt < 0.001)
            {
                return;
            }
            if (dt > 0.05)
            {
                dt = 0.05;
            }
            _eqLastElapsed = now;

            // Smooth panel fade in/out
            double targetOpacity = _eqShouldBeActive ? 1.0 : 0.0;
            double opacityRate = _eqShouldBeActive ? 12.0 : 6.5;
            _eqOpacity += (targetOpacity - _eqOpacity) * (1.0 - Math.Exp(-dt * opacityRate));
            EqPanel.Opacity = Math.Max(0.0, Math.Min(1.0, _eqOpacity));

            double mediaTime = (PlayerElement != null && PlayerElement.NaturalDuration.HasTimeSpan)
                ? PlayerElement.Position.TotalSeconds
                : now;

            double vol = VolumeSlider != null ? Math.Max(0.0, Math.Min(1.0, VolumeSlider.Value)) : 0.7;
            double volumeGain = 0.30 + (0.70 * Math.Pow(vol, 0.65));

            // Generate subtle rhythmic energy impulses for realistic bass/mid punch
            if (_eqShouldBeActive && now >= _eqNextImpulseTime)
            {
                _eqImpulseStrength = 0.38 + (_eqRandom.NextDouble() * 0.62);
                _eqNextImpulseTime = now + 0.14 + (_eqRandom.NextDouble() * 0.16);
            }
            _eqImpulseStrength *= Math.Exp(-dt * 8.0);

            if (_eqShouldBeActive)
            {
                bool hasRealFft = _wasapiSpectrum.TryCopyBands(_wasapiBands);
                if (hasRealFft)
                {
                    for (int i = 0; i < EqBandCount; i++)
                    {
                        _eqRawTarget[i] = Math.Max(0.06, Math.Min(1.0, _wasapiBands[i]));
                    }
                }
                else
                {
                    for (int i = 0; i < EqBandCount; i++)
                    {
                        double bandNorm = i / (double)(EqBandCount - 1);
                        // Arch-like spectrum weighting: warm bass, rich mids, nimble highs
                        double bandWeight = i < 3
                            ? (0.92 - i * 0.06)
                            : (i < 8 ? 0.96 - Math.Abs(bandNorm - 0.45) * 0.55 : 0.68 - (bandNorm - 0.65) * 0.45);

                        double wave1 = 0.5 + 0.5 * Math.Sin((mediaTime * (5.8 + i * 0.62)) + (i * 0.85));
                        double wave2 = 0.5 + 0.5 * Math.Sin((mediaTime * (11.3 - i * 0.41)) + (i * 1.9));
                        double wave3 = 0.5 + 0.5 * Math.Cos((now * (3.7 + i * 0.9)) + (i * 0.5));
                        double energy = (wave1 * 0.46) + (wave2 * 0.34) + (wave3 * 0.20);

                        double impulseWeight = i < 4 ? (1.0 - i * 0.18) : (i < 8 ? 0.45 : 0.25);
                        double raw = (0.12 + energy * 0.72 + _eqImpulseStrength * 0.48 * impulseWeight) * bandWeight * volumeGain;
                        _eqRawTarget[i] = Math.Max(0.08, Math.Min(1.0, raw));
                    }
                }

                // 3-tap neighbor coupling so bars flow organically like an FFT curve
                for (int i = 0; i < EqBandCount; i++)
                {
                    double center = _eqRawTarget[i];
                    double left = i > 0 ? _eqRawTarget[i - 1] : center;
                    double right = i < EqBandCount - 1 ? _eqRawTarget[i + 1] : center;
                    _eqTarget[i] = (left * 0.18) + (center * 0.64) + (right * 0.18);
                }
            }
            else
            {
                for (int i = 0; i < EqBandCount; i++)
                {
                    _eqTarget[i] = 0.06;
                }
            }

            double attackFactor = 1.0 - Math.Exp(-dt * 24.0);
            double releaseFactor = 1.0 - Math.Exp(-dt * 7.8);
            bool anyActive = false;

            for (int i = 0; i < EqBandCount; i++)
            {
                double level = _eqLevel[i];
                double target = _eqTarget[i];
                double k = target > level ? attackFactor : releaseFactor;
                level += (target - level) * k;
                level = Math.Max(0.06, Math.Min(1.0, level));
                _eqLevel[i] = level;

                // Peak hold cap with smooth gravity fall
                double peak = _eqPeak[i];
                if (level >= peak)
                {
                    peak = level;
                    _eqPeakVel[i] = 0.0;
                    _eqPeakHold[i] = 0.22;
                }
                else if (_eqPeakHold[i] > 0.0)
                {
                    _eqPeakHold[i] -= dt;
                }
                else
                {
                    _eqPeakVel[i] += dt * 3.8;
                    peak -= _eqPeakVel[i] * dt;
                    if (peak < level)
                    {
                        peak = level;
                        _eqPeakVel[i] = 0.0;
                    }
                }
                _eqPeak[i] = Math.Max(0.08, Math.Min(1.0, peak));

                if (_eqBarScales[i] != null)
                {
                    _eqBarScales[i].ScaleY = level;
                }
                if (_eqPeakTransforms[i] != null)
                {
                    double peakPx = Math.Max(2.0, (_eqPeak[i] * EqBarMaxHeight));
                    double yOffset = -Math.Min(EqBarMaxHeight - 2.0, peakPx - 2.0);
                    _eqPeakTransforms[i].Y = yOffset;
                }

                if (level > 0.085 || peak > 0.10)
                {
                    anyActive = true;
                }
            }

            if (!_eqShouldBeActive && !anyActive && _eqOpacity <= 0.02)
            {
                StopVisualizerImmediate();
            }
        }

        private void SeekSlider_DragStarted(object sender, DragStartedEventArgs e)
        {
            _isDraggingSeek = true;
        }

        private void SeekSlider_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            _isDraggingSeek = false;
            CommitSeekToSliderValue();
        }

        private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (PlayerElement.Source == null || !PlayerElement.NaturalDuration.HasTimeSpan)
            {
                return;
            }
            _isDraggingSeek = true;
        }

        private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingSeek)
            {
                _isDraggingSeek = false;
                CommitSeekToSliderValue();
            }
        }

        private void SeekSlider_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (_isDraggingSeek)
            {
                _isDraggingSeek = false;
                CommitSeekToSliderValue();
            }
        }

        private void CommitSeekToSliderValue()
        {
            if (PlayerElement.Source == null || !PlayerElement.NaturalDuration.HasTimeSpan)
            {
                return;
            }
            TimeSpan total = PlayerElement.NaturalDuration.TimeSpan;
            double clamped = Math.Max(0.0, Math.Min(total.TotalSeconds, SeekSlider.Value));
            TimeSpan target = TimeSpan.FromSeconds(clamped);
            try
            {
                PlayerElement.Position = target;
            }
            catch (Exception)
            {
            }
            UpdateTimeDisplay(target, total);
        }

        private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingSeek || PlayerElement.Source == null)
            {
                return;
            }
            TimeSpan total = GetTotalDuration();
            if (total <= TimeSpan.Zero)
            {
                return;
            }
            double clamped = Math.Max(0.0, Math.Min(total.TotalSeconds, SeekSlider.Value));
            TimeSpan target = TimeSpan.FromSeconds(clamped);
            if (!_isDraggingSeek)
            {
                try
                {
                    PlayerElement.Position = target;
                }
                catch (Exception)
                {
                }
            }
            UpdateTimeDisplay(target, total);
        }

        private void SeekSlider_MouseEnter(object sender, MouseEventArgs e)
        {
            if (PlayerElement.Source == null || !PlayerElement.NaturalDuration.HasTimeSpan)
            {
                return;
            }
            _isHoveringTimeline = true;
            UpdatePreviewPosition(e);
            PreviewCard.Visibility = Visibility.Visible;
        }

        private void SeekSlider_MouseMove(object sender, MouseEventArgs e)
        {
            if (PlayerElement.Source == null || !PlayerElement.NaturalDuration.HasTimeSpan)
            {
                HidePreviewCard();
                return;
            }
            _isHoveringTimeline = true;
            UpdatePreviewPosition(e);
            if (PreviewCard.Visibility != Visibility.Visible)
            {
                PreviewCard.Visibility = Visibility.Visible;
            }
        }

        private void SeekSlider_MouseLeave(object sender, MouseEventArgs e)
        {
            _isHoveringTimeline = false;
            _previewThrottleTimer.Stop();
            HidePreviewCard();
        }

        private void UpdatePreviewPosition(MouseEventArgs e)
        {
            double sliderWidth = SeekSlider.ActualWidth;
            if (sliderWidth <= 0.0 || !PlayerElement.NaturalDuration.HasTimeSpan)
            {
                return;
            }

            Point posOnSlider = e.GetPosition(SeekSlider);
            double ratio = Math.Max(0.0, Math.Min(1.0, posOnSlider.X / sliderWidth));
            TimeSpan totalDuration = PlayerElement.NaturalDuration.TimeSpan;
            TimeSpan targetTime = TimeSpan.FromSeconds(totalDuration.TotalSeconds * ratio);

            // Immediately show exact timecode while background decoder seek is throttled
            PreviewTimeText.Text = FormatTimecode(targetTime);

            // Clamp card X inside the PreviewOverlayCanvas bounds so it never clips outside the player
            Point posOnCanvas = e.GetPosition(PreviewOverlayCanvas);
            double canvasWidth = PreviewOverlayCanvas.ActualWidth;
            double maxLeft = Math.Max(0.0, canvasWidth - PreviewWidth);
            double desiredLeft = posOnCanvas.X - (PreviewWidth / 2.0);
            double clampedLeft = Math.Max(0.0, Math.Min(maxLeft, desiredLeft));
            Canvas.SetLeft(PreviewCard, clampedLeft);

            _pendingPreviewPosition = targetTime;
            if (!_previewThrottleTimer.IsEnabled)
            {
                _previewThrottleTimer.Start();
            }
        }

        private void PreviewThrottleTimer_Tick(object sender, EventArgs e)
        {
            _previewThrottleTimer.Stop();
            if (!_isHoveringTimeline || !_isPreviewMediaOpened || _previewPlayer == null)
            {
                return;
            }

            try
            {
                _previewPlayer.Position = _pendingPreviewPosition;
            }
            catch (Exception)
            {
                // Ignore transient codec seek errors while scrubbing rapidly
            }
        }

        private void HidePreviewCard()
        {
            if (PreviewCard != null)
            {
                PreviewCard.Visibility = Visibility.Collapsed;
            }
        }

        public void SetSelectedVideoQuality(VideoStreamQuality quality)
        {
            _selectedVideoQuality = quality;
            if (QualityComboBox == null)
            {
                return;
            }
            _isSyncingQuality = true;
            try
            {
                int idx = quality == VideoStreamQuality.P720 ? 1 : (quality == VideoStreamQuality.P480 ? 2 : 0);
                QualityComboBox.SelectedIndex = idx;
                UpdateQualityTooltip(quality);
            }
            finally
            {
                _isSyncingQuality = false;
            }
        }

        private void UpdateQualityTooltip(VideoStreamQuality quality)
        {
            if (QualityComboBox == null)
            {
                return;
            }
            if (quality == VideoStreamQuality.P480)
            {
                QualityComboBox.ToolTip = "480p: если источник один — экономичный 1 поток без фоновой предзагрузки видео";
            }
            else if (quality == VideoStreamQuality.P720)
            {
                QualityComboBox.ToolTip = "720p: если источник один — сбалансированная буферизация в 2 потока";
            }
            else
            {
                QualityComboBox.ToolTip = "1080p: максимум качества и быстрая буферизация в 4 потока";
            }
        }

        private void QualityComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSyncingQuality || QualityComboBox == null)
            {
                return;
            }
            ComboBoxItem item = QualityComboBox.SelectedItem as ComboBoxItem;
            string tag = item != null ? item.Tag as string : null;
            VideoStreamQuality next = VideoStreamQuality.P1080;
            if (string.Equals(tag, "P480", StringComparison.OrdinalIgnoreCase))
            {
                next = VideoStreamQuality.P480;
            }
            else if (string.Equals(tag, "P720", StringComparison.OrdinalIgnoreCase))
            {
                next = VideoStreamQuality.P720;
            }
            _selectedVideoQuality = next;
            UpdateQualityTooltip(next);
            Action<VideoStreamQuality> handler = VideoQualityChanged;
            if (handler != null)
            {
                handler(next);
            }
        }

        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsLoaded)
            {
                return;
            }
            if (VolumeSlider != null && VolumeSlider.Value > 0.0 && _isMuted)
            {
                _isMuted = false;
            }
            ApplyAudioState();
        }

        private TimeSpan GetTotalDuration()
        {
            return PlayerElement.NaturalDuration.HasTimeSpan
                ? PlayerElement.NaturalDuration.TimeSpan
                : TimeSpan.Zero;
        }

        private void UpdateTimeDisplay(TimeSpan current, TimeSpan total)
        {
            if (TimeDisplayText != null)
            {
                TimeDisplayText.Text = FormatTimecode(current) + " / " + FormatTimecode(total);
            }
        }

        public static string FormatTimecode(TimeSpan time)
        {
            if (time < TimeSpan.Zero)
            {
                time = TimeSpan.Zero;
            }
            if (time.TotalHours >= 1.0)
            {
                return time.ToString(@"hh\:mm\:ss");
            }
            return time.ToString(@"mm\:ss");
        }

        public void SetCinemaChrome(bool enabled)
        {
            if (PlayerRoot != null)
            {
                if (enabled)
                {
                    PlayerRoot.BorderThickness = new Thickness(0);
                    PlayerRoot.Padding = new Thickness(0);
                    PlayerRoot.CornerRadius = new CornerRadius(0);
                    PlayerRoot.Background = Brushes.Black;
                }
                else
                {
                    PlayerRoot.BorderThickness = new Thickness(1);
                    PlayerRoot.Padding = new Thickness(14);
                    PlayerRoot.SetResourceReference(Border.CornerRadiusProperty, "AppCornerRadius");
                    PlayerRoot.SetResourceReference(Border.BackgroundProperty, "BgSurface");
                }
            }

            if (VideoStageBorder != null)
            {
                if (enabled)
                {
                    VideoStageBorder.CornerRadius = new CornerRadius(0);
                }
                else
                {
                    VideoStageBorder.SetResourceReference(Border.CornerRadiusProperty, "AppInnerCornerRadius");
                }
            }

            if (ControlsBar != null)
            {
                ControlsBar.Margin = enabled ? new Thickness(18, 10, 18, 14) : new Thickness(0, 12, 0, 0);
            }
        }
    }
}
