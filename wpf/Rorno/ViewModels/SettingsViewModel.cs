using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using Rorno.Converters;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.ViewModels
{
    public class AnimationSpeedOption : ObservableObject
    {
        private bool _isSelected;

        public string Label { get; set; }
        public AnimationSpeed Value { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }

        public AnimationSpeedOption(string label, AnimationSpeed value)
        {
            Label = label;
            Value = value;
        }
    }

    public class ThemeOption : ObservableObject
    {
        private bool _isSelected;

        public string Name { get; set; }
        public string PaletteHint { get; set; }
        public AppTheme Value { get; set; }
        public Brush Swatch1 { get; set; }
        public Brush Swatch2 { get; set; }
        public Brush Swatch3 { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }

        public ThemeOption(string name, string paletteHint, AppTheme value, string swatch1Hex, string swatch2Hex, string swatch3Hex)
        {
            Name = name;
            PaletteHint = paletteHint;
            Value = value;
            Swatch1 = CreateFrozenBrush(swatch1Hex);
            Swatch2 = CreateFrozenBrush(swatch2Hex);
            Swatch3 = CreateFrozenBrush(swatch3Hex);
        }

        private static Brush CreateFrozenBrush(string hex)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    public class HomeViewModeOption : ObservableObject
    {
        private bool _isSelected;

        public string Label { get; set; }
        public string Description { get; set; }
        public HomeViewMode Value { get; set; }

        public bool IsGrid { get { return Value == HomeViewMode.Grid; } }
        public bool IsTiles { get { return Value == HomeViewMode.Tiles; } }
        public bool IsCompact { get { return Value == HomeViewMode.Compact; } }
        public bool IsList { get { return Value == HomeViewMode.List; } }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }

        public HomeViewModeOption(string label, string description, HomeViewMode value)
        {
            Label = label;
            Description = description;
            Value = value;
        }
    }

    public class SettingsViewModel : ObservableObject
    {
        private readonly JsonSettingsService _settingsService;
        private readonly AppSettings _settings;
        private readonly Action _onAppearanceChanged;
        private readonly Action _onFieldsChanged;

        private AnimationSpeed _selectedAnimationSpeed;
        private bool _blurEnabled;
        private bool _blurPhotos;
        private bool _blurVideos;
        private double _blurRadius;
        private AppTheme _selectedTheme;
        private string _selectedFont;
        private double _cornerRadius;
        private bool _performanceMode;
        private HomeViewMode _selectedHomeViewMode;
        private string _newFieldLabel;
        private string _newFieldValue;
        private string _saveMessage;
        private string _newBlacklistTag;
        private string _cacheSummaryText;
        private string _imageCacheSizeText;
        private string _videoCacheSizeText;
        private string _pinnedCacheSizeText;
        private readonly Random _rng = new Random();

        public ObservableCollection<AnimationSpeedOption> AnimationSpeedOptions { get; private set; }
        public ObservableCollection<HomeViewModeOption> HomeViewModeOptions { get; private set; }
        public ObservableCollection<ThemeOption> ThemeOptions { get; private set; }
        public ObservableCollection<string> AvailableFonts { get; private set; }
        public ObservableCollection<CardFieldConfig> CardFields { get; private set; }
        public ObservableCollection<string> BlacklistedTags { get; private set; }

        public event Action<string> FeedbackMessage;
        public event Action BlacklistChanged;
        public event Action QualityChanged;
        public event Action<VideoStreamQuality> VideoQualityChanged;
        public event Action CacheCleared;

        public AnimationSpeed SelectedAnimationSpeed
        {
            get { return _selectedAnimationSpeed; }
            set
            {
                if (SetProperty(ref _selectedAnimationSpeed, value))
                {
                    _settings.AnimationSpeed = value;
                    RaisePropertyChanged(nameof(AnimationDurationMs));
                    UpdateSelectedAnimationSpeedFlags();
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public int AnimationDurationMs
        {
            get { return PerformanceMode ? 0 : (int)_selectedAnimationSpeed; }
        }

        public bool BlurEnabled
        {
            get { return _blurEnabled; }
            set
            {
                if (SetProperty(ref _blurEnabled, value))
                {
                    _settings.BlurEnabled = value;
                    RaisePropertyChanged(nameof(EffectiveBlurRadius));
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public bool BlurPhotos
        {
            get { return _blurPhotos; }
            set
            {
                if (SetProperty(ref _blurPhotos, value))
                {
                    _settings.BlurPhotos = value;
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public bool BlurVideos
        {
            get { return _blurVideos; }
            set
            {
                if (SetProperty(ref _blurVideos, value))
                {
                    _settings.BlurVideos = value;
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public double BlurRadius
        {
            get { return _blurRadius; }
            set
            {
                double clamped = Math.Max(0.0, Math.Min(100.0, Math.Round(value)));
                if (SetProperty(ref _blurRadius, clamped))
                {
                    _settings.BlurRadius = clamped;
                    RaisePropertyChanged(nameof(EffectiveBlurRadius));
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public double EffectiveBlurRadius
        {
            get { return (PerformanceMode || !_blurEnabled) ? 0.0 : _blurRadius; }
        }

        public AppTheme SelectedTheme
        {
            get { return _selectedTheme; }
            set
            {
                if (SetProperty(ref _selectedTheme, value))
                {
                    _settings.Theme = value;
                    ThemeService.ApplyTheme(value);
                    ThemeService.ApplyFont(_selectedFont);
                    ThemeService.ApplyCornerRadius(_cornerRadius);
                    ThemeService.ApplyPerformanceMode(_performanceMode);
                    UpdateSelectedThemeFlags();
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public string SelectedFont
        {
            get { return _selectedFont; }
            set
            {
                if (SetProperty(ref _selectedFont, value))
                {
                    _settings.AppFont = value;
                    ThemeService.ApplyFont(value);
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public double CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                double clamped = Math.Max(0.0, Math.Min(20.0, Math.Round(value)));
                if (SetProperty(ref _cornerRadius, clamped))
                {
                    _settings.CornerRadius = clamped;
                    ThemeService.ApplyCornerRadius(clamped);
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public bool PerformanceMode
        {
            get { return _performanceMode; }
            set
            {
                if (SetProperty(ref _performanceMode, value))
                {
                    _settings.PerformanceMode = value;
                    ThemeService.ApplyPerformanceMode(value);
                    RaisePropertyChanged(nameof(AnimationDurationMs));
                    RaisePropertyChanged(nameof(EffectiveBlurRadius));
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public HomeViewMode SelectedHomeViewMode
        {
            get { return _selectedHomeViewMode; }
            set
            {
                if (SetProperty(ref _selectedHomeViewMode, value))
                {
                    _settings.HomeViewMode = value;
                    RaisePropertyChanged(nameof(IsViewModeGrid));
                    RaisePropertyChanged(nameof(IsViewModeTiles));
                    RaisePropertyChanged(nameof(IsViewModeCompact));
                    RaisePropertyChanged(nameof(IsViewModeList));
                    UpdateSelectedViewModeFlags();
                    SaveQuietly();
                    NotifyAppearanceChanged();
                }
            }
        }

        public bool IsViewModeGrid { get { return _selectedHomeViewMode == HomeViewMode.Grid; } }
        public bool IsViewModeTiles { get { return _selectedHomeViewMode == HomeViewMode.Tiles; } }
        public bool IsViewModeCompact { get { return _selectedHomeViewMode == HomeViewMode.Compact; } }
        public bool IsViewModeList { get { return _selectedHomeViewMode == HomeViewMode.List; } }

        public string NewFieldLabel
        {
            get { return _newFieldLabel; }
            set { SetProperty(ref _newFieldLabel, value); }
        }

        public string NewFieldValue
        {
            get { return _newFieldValue; }
            set { SetProperty(ref _newFieldValue, value); }
        }

        public string SaveMessage
        {
            get { return _saveMessage; }
            set { SetProperty(ref _saveMessage, value); }
        }

        public double DefaultVideoVolume
        {
            get { return _settings.DefaultVideoVolume; }
            set
            {
                double clamped = Math.Max(0.0, Math.Min(1.0, value));
                _settings.DefaultVideoVolume = clamped;
                RaisePropertyChanged(nameof(DefaultVideoVolume));
                RaisePropertyChanged(nameof(DefaultVideoVolumePercent));
                SaveQuietly();
            }
        }

        public string DefaultVideoVolumePercent
        {
            get { return Math.Round(_settings.DefaultVideoVolume * 100.0) + "%"; }
        }

        public int MaxDownloadSizeMb
        {
            get { return _settings.MaxDownloadSizeMb; }
            set
            {
                int clamped = Math.Max(0, Math.Min(2000, value));
                _settings.MaxDownloadSizeMb = clamped;
                RaisePropertyChanged(nameof(MaxDownloadSizeMb));
                SaveQuietly();
            }
        }

        public void SetPreviewQuality(PreviewQualityMode mode)
        {
            if (_settings.PreviewQuality == mode && FastImageConverter.QualityMode == mode)
            {
                return;
            }
            _settings.PreviewQuality = mode;
            FastImageConverter.QualityMode = mode;
            FastImageConverter.ClearMemoryCache();
            RaisePropertyChanged(nameof(IsPreviewQualityEco));
            RaisePropertyChanged(nameof(IsPreviewQualityFast));
            RaisePropertyChanged(nameof(IsPreviewQualitySharp));
            SaveQuietly();
            Action handler = QualityChanged;
            if (handler != null)
            {
                handler();
            }
        }

        public bool IsPreviewQualityEco
        {
            get { return _settings.PreviewQuality == PreviewQualityMode.Eco; }
            set
            {
                if (value)
                {
                    SetPreviewQuality(PreviewQualityMode.Eco);
                }
            }
        }

        public bool IsPreviewQualityFast
        {
            get { return _settings.PreviewQuality == PreviewQualityMode.Fast; }
            set
            {
                if (value)
                {
                    SetPreviewQuality(PreviewQualityMode.Fast);
                }
            }
        }

        public bool IsPreviewQualitySharp
        {
            get { return _settings.PreviewQuality == PreviewQualityMode.Sharp; }
            set
            {
                if (value)
                {
                    SetPreviewQuality(PreviewQualityMode.Sharp);
                }
            }
        }

        public bool ViewerLoadFastSample
        {
            get { return _settings.ViewerLoadFastSample; }
            set
            {
                if (_settings.ViewerLoadFastSample == value)
                {
                    return;
                }
                _settings.ViewerLoadFastSample = value;
                RaisePropertyChanged(nameof(ViewerLoadFastSample));
                SaveQuietly();
                Action handler = QualityChanged;
                if (handler != null)
                {
                    handler();
                }
            }
        }

        public void SetVideoQuality(VideoStreamQuality quality)
        {
            if (_settings.PreferredVideoQuality == quality && MediaCacheService.ActiveVideoQuality == quality)
            {
                return;
            }
            _settings.PreferredVideoQuality = quality;
            MediaCacheService.ApplyTurboStream(_settings.EnableTurboStream, quality);
            RaisePropertyChanged(nameof(PreferredVideoQuality));
            RaisePropertyChanged(nameof(IsVideoQuality1080p));
            RaisePropertyChanged(nameof(IsVideoQuality720p));
            RaisePropertyChanged(nameof(IsVideoQuality480p));
            SaveQuietly();
            Action<VideoStreamQuality> handler = VideoQualityChanged;
            if (handler != null)
            {
                handler(quality);
            }
        }

        public int MaxVideoCacheMb
        {
            get { return _settings.MaxVideoCacheMb > 0 ? _settings.MaxVideoCacheMb : 1536; }
            set
            {
                int clamped = Math.Max(256, Math.Min(8192, value));
                if (_settings.MaxVideoCacheMb == clamped)
                {
                    return;
                }
                _settings.MaxVideoCacheMb = clamped;
                MediaCacheService.SetMaxVideoCacheMb(clamped);
                RaisePropertyChanged(nameof(MaxVideoCacheMb));
                RaisePropertyChanged(nameof(MaxVideoCacheLabel));
                SaveQuietly();
            }
        }

        public string MaxVideoCacheLabel
        {
            get
            {
                int mb = MaxVideoCacheMb;
                if (mb >= 1024)
                {
                    return (mb / 1024.0).ToString("0.#") + " ГБ";
                }
                return mb + " МБ";
            }
        }

        public int PlaylistPreloadCount
        {
            get { return Math.Max(0, Math.Min(5, _settings.PlaylistPreloadCount)); }
            set
            {
                int clamped = Math.Max(0, Math.Min(5, value));
                if (_settings.PlaylistPreloadCount == clamped)
                {
                    return;
                }
                _settings.PlaylistPreloadCount = clamped;
                RaisePropertyChanged(nameof(PlaylistPreloadCount));
                RaisePropertyChanged(nameof(PlaylistPreloadLabel));
                SaveQuietly();
            }
        }

        public string PlaylistPreloadLabel
        {
            get
            {
                int count = PlaylistPreloadCount;
                if (count <= 0)
                {
                    return "Выкл.";
                }
                if (count == 1)
                {
                    return "1 след. видео";
                }
                if (count < 5)
                {
                    return count + " след. видео";
                }
                return count + " след. видео";
            }
        }

        public bool EnableTurboStream
        {
            get { return _settings.EnableTurboStream; }
            set
            {
                if (_settings.EnableTurboStream == value)
                {
                    return;
                }
                _settings.EnableTurboStream = value;
                MediaCacheService.ApplyTurboStream(value, _settings.PreferredVideoQuality);
                RaisePropertyChanged(nameof(EnableTurboStream));
                SaveQuietly();
                Action qHandler = QualityChanged;
                if (qHandler != null)
                {
                    qHandler();
                }
                Action<VideoStreamQuality> vHandler = VideoQualityChanged;
                if (vHandler != null)
                {
                    vHandler(_settings.PreferredVideoQuality);
                }
            }
        }

        public bool AutoPlayNextVideo
        {
            get { return _settings.AutoPlayNextVideo; }
            set
            {
                if (_settings.AutoPlayNextVideo == value)
                {
                    return;
                }
                _settings.AutoPlayNextVideo = value;
                RaisePropertyChanged(nameof(AutoPlayNextVideo));
                SaveQuietly();
            }
        }

        public VideoStreamQuality PreferredVideoQuality
        {
            get { return _settings.PreferredVideoQuality; }
            set { SetVideoQuality(value); }
        }

        public bool IsVideoQuality1080p
        {
            get { return _settings.PreferredVideoQuality == VideoStreamQuality.P1080; }
            set
            {
                if (value)
                {
                    SetVideoQuality(VideoStreamQuality.P1080);
                }
            }
        }

        public bool IsVideoQuality720p
        {
            get { return _settings.PreferredVideoQuality == VideoStreamQuality.P720; }
            set
            {
                if (value)
                {
                    SetVideoQuality(VideoStreamQuality.P720);
                }
            }
        }

        public bool IsVideoQuality480p
        {
            get { return _settings.PreferredVideoQuality == VideoStreamQuality.P480; }
            set
            {
                if (value)
                {
                    SetVideoQuality(VideoStreamQuality.P480);
                }
            }
        }

        public bool EnableDirectMp4Streaming
        {
            get { return _settings.EnableDirectMp4Streaming; }
            set { _settings.EnableDirectMp4Streaming = value; RaisePropertyChanged(nameof(EnableDirectMp4Streaming)); SaveQuietly(); }
        }

        public bool EnableAutoPauseOnDeactivate
        {
            get { return _settings.EnableAutoPauseOnDeactivate; }
            set { _settings.EnableAutoPauseOnDeactivate = value; RaisePropertyChanged(nameof(EnableAutoPauseOnDeactivate)); SaveQuietly(); }
        }

        public bool EnableInfiniteScroll
        {
            get { return _settings.EnableInfiniteScroll; }
            set { _settings.EnableInfiniteScroll = value; RaisePropertyChanged(nameof(EnableInfiniteScroll)); SaveQuietly(); }
        }

        public bool EnableRadialBlur
        {
            get { return _settings.EnableRadialBlur; }
            set { _settings.EnableRadialBlur = value; RaisePropertyChanged(nameof(EnableRadialBlur)); SaveQuietly(); NotifyAppearanceChanged(); }
        }

        public bool EnableDynamicTabAccent
        {
            get { return _settings.EnableDynamicTabAccent; }
            set { _settings.EnableDynamicTabAccent = value; RaisePropertyChanged(nameof(EnableDynamicTabAccent)); SaveQuietly(); NotifyAppearanceChanged(); }
        }

        public bool EnableAmbilight
        {
            get { return _settings.EnableAmbilight; }
            set { _settings.EnableAmbilight = value; RaisePropertyChanged(nameof(EnableAmbilight)); SaveQuietly(); }
        }

        public bool EnableLikeParticles
        {
            get { return _settings.EnableLikeParticles; }
            set { _settings.EnableLikeParticles = value; RaisePropertyChanged(nameof(EnableLikeParticles)); SaveQuietly(); }
        }

        public bool EnableUiSounds
        {
            get { return _settings.EnableUiSounds; }
            set
            {
                _settings.EnableUiSounds = value;
                SoundEffectService.IsEnabled = value;
                RaisePropertyChanged(nameof(EnableUiSounds));
                SaveQuietly();
            }
        }

        public bool EnableVignette
        {
            get { return _settings.EnableVignette; }
            set { _settings.EnableVignette = value; RaisePropertyChanged(nameof(EnableVignette)); SaveQuietly(); }
        }

        public string HotKeyLike
        {
            get { return _settings.HotKeyLike; }
            set { _settings.HotKeyLike = NormalizeKey(value, "L"); RaisePropertyChanged(nameof(HotKeyLike)); SaveQuietly(); }
        }

        public string HotKeyDownload
        {
            get { return _settings.HotKeyDownload; }
            set { _settings.HotKeyDownload = NormalizeKey(value, "D"); RaisePropertyChanged(nameof(HotKeyDownload)); SaveQuietly(); }
        }

        public string HotKeyBlur
        {
            get { return _settings.HotKeyBlur; }
            set { _settings.HotKeyBlur = NormalizeKey(value, "B"); RaisePropertyChanged(nameof(HotKeyBlur)); SaveQuietly(); }
        }

        public string HotKeyCinema
        {
            get { return _settings.HotKeyCinema; }
            set { _settings.HotKeyCinema = NormalizeKey(value, "F"); RaisePropertyChanged(nameof(HotKeyCinema)); SaveQuietly(); }
        }

        public string HotKeyPanic
        {
            get { return _settings.HotKeyPanic; }
            set { _settings.HotKeyPanic = NormalizeKey(value, "H"); RaisePropertyChanged(nameof(HotKeyPanic)); SaveQuietly(); }
        }

        public string HotKeyRandom
        {
            get { return _settings.HotKeyRandom; }
            set { _settings.HotKeyRandom = NormalizeKey(value, "R"); RaisePropertyChanged(nameof(HotKeyRandom)); SaveQuietly(); }
        }

        public string HotKeyTechInfo
        {
            get { return _settings.HotKeyTechInfo; }
            set { _settings.HotKeyTechInfo = NormalizeKey(value, "I"); RaisePropertyChanged(nameof(HotKeyTechInfo)); SaveQuietly(); }
        }

        public string NewBlacklistTag
        {
            get { return _newBlacklistTag; }
            set { SetProperty(ref _newBlacklistTag, value); }
        }

        public string CacheSummaryText
        {
            get { return _cacheSummaryText; }
            set { SetProperty(ref _cacheSummaryText, value); }
        }

        public string ImageCacheSizeText
        {
            get { return _imageCacheSizeText; }
            set { SetProperty(ref _imageCacheSizeText, value); }
        }

        public string VideoCacheSizeText
        {
            get { return _videoCacheSizeText; }
            set { SetProperty(ref _videoCacheSizeText, value); }
        }

        public string PinnedCacheSizeText
        {
            get { return _pinnedCacheSizeText; }
            set { SetProperty(ref _pinnedCacheSizeText, value); }
        }

        public ICommand AddFieldCommand { get; private set; }
        public ICommand RemoveFieldCommand { get; private set; }
        public ICommand SaveSettingsCommand { get; private set; }
        public ICommand ApplyThemeCommand { get; private set; }
        public ICommand SetHomeViewModeCommand { get; private set; }
        public ICommand SetAnimationSpeedCommand { get; private set; }
        public ICommand AddBlacklistTagCommand { get; private set; }
        public ICommand RemoveBlacklistTagCommand { get; private set; }
        public ICommand ClearCacheCommand { get; private set; }
        public ICommand ClearOldVideosCommand { get; private set; }
        public ICommand RefreshCacheCommand { get; private set; }
        public ICommand RandomizeThemeCommand { get; private set; }

        public SettingsViewModel(
            JsonSettingsService settingsService,
            AppSettings settings,
            Action onAppearanceChanged,
            Action onFieldsChanged)
        {
            _settingsService = settingsService;
            _settings = settings;
            _onAppearanceChanged = onAppearanceChanged;
            _onFieldsChanged = onFieldsChanged;

            AnimationSpeedOptions = new ObservableCollection<AnimationSpeedOption>
            {
                new AnimationSpeedOption("Плавнее (350 мс)", AnimationSpeed.Smooth),
                new AnimationSpeedOption("Резче (120 мс)", AnimationSpeed.Snappy),
                new AnimationSpeedOption("Без анимаций (0 мс)", AnimationSpeed.Off)
            };

            HomeViewModeOptions = new ObservableCollection<HomeViewModeOption>
            {
                new HomeViewModeOption("Сетка", "Крупные карточки с метаданными и кнопкой скачивания", HomeViewMode.Grid),
                new HomeViewModeOption("Плитка", "Плотная мозаика из превью с оверлеем", HomeViewMode.Tiles),
                new HomeViewModeOption("Компактный", "Больше карточек в ряд, меньше отступы", HomeViewMode.Compact),
                new HomeViewModeOption("Список", "Горизонтальные строки с миниатюрой", HomeViewMode.List)
            };

            ThemeOptions = new ObservableCollection<ThemeOption>
            {
                new ThemeOption("Oled", "#0A0A0C / #121216 / #FF6B00", AppTheme.Oled, "#0A0A0C", "#121216", "#FF6B00"),
                new ThemeOption("Graphite", "#141518 / #1C1E24 / #6488EA", AppTheme.Graphite, "#141518", "#1C1E24", "#6488EA"),
                new ThemeOption("Paper", "#F6F5F2 / #FFFFFF / #18181B", AppTheme.Paper, "#F6F5F2", "#FFFFFF", "#18181B"),
                new ThemeOption("Nordic", "#1B212C / #242B38 / #88C0D0", AppTheme.Nordic, "#1B212C", "#242B38", "#88C0D0"),
                new ThemeOption("Frosted", "Полупрозрачный графит", AppTheme.Frosted, "#12161E", "#222938", "#5EA8FF"),
                new ThemeOption("Monochrome", "#0D0D0D / #161616 / #FFFFFF", AppTheme.Monochrome, "#0D0D0D", "#161616", "#FFFFFF")
            };

            AvailableFonts = new ObservableCollection<string>
            {
                "Segoe UI",
                "Segoe UI Variable Display",
                "Cascadia Mono",
                "Consolas",
                "Calibri",
                "Trebuchet MS"
            };

            CardFields = settings.CardFields ?? AppSettings.CreateDefaultCardFields();
            _settings.CardFields = CardFields;
            SubscribeCardFields();

            _selectedAnimationSpeed = settings.AnimationSpeed;
            _blurEnabled = settings.BlurEnabled;
            _blurPhotos = settings.BlurPhotos;
            _blurVideos = settings.BlurVideos;
            _blurRadius = Math.Max(0.0, Math.Min(100.0, settings.BlurRadius));
            _selectedTheme = settings.Theme;
            _selectedFont = AvailableFonts.Contains(settings.AppFont) ? settings.AppFont : "Segoe UI";
            _cornerRadius = settings.CornerRadius;
            _performanceMode = settings.PerformanceMode;
            _selectedHomeViewMode = settings.HomeViewMode;
            _newFieldLabel = string.Empty;
            _newFieldValue = string.Empty;
            _saveMessage = string.Empty;
            UpdateSelectedThemeFlags();
            UpdateSelectedViewModeFlags();
            UpdateSelectedAnimationSpeedFlags();

            BlacklistedTags = settings.BlacklistedTags ?? new ObservableCollection<string>();
            _settings.BlacklistedTags = BlacklistedTags;
            _newBlacklistTag = string.Empty;
            _cacheSummaryText = "Вычисление...";

            AddFieldCommand = new RelayCommand(AddField);
            RemoveFieldCommand = new RelayCommand(RemoveField);
            SaveSettingsCommand = new RelayCommand(SaveExplicitly);
            AddBlacklistTagCommand = new RelayCommand(AddBlacklistTag);
            RemoveBlacklistTagCommand = new RelayCommand(RemoveBlacklistTag);
            ClearCacheCommand = new RelayCommand(ClearCache);
            ClearOldVideosCommand = new RelayCommand(ClearOldVideos);
            RefreshCacheCommand = new RelayCommand(RefreshCacheStats);
            RandomizeThemeCommand = new RelayCommand(RandomizeTheme);
            ApplyThemeCommand = new RelayCommand(param =>
            {
                if (param is AppTheme)
                {
                    SelectedTheme = (AppTheme)param;
                }
            });
            SetHomeViewModeCommand = new RelayCommand(param =>
            {
                if (param is HomeViewMode)
                {
                    SelectedHomeViewMode = (HomeViewMode)param;
                    SaveMessage = "Вид главного экрана обновлён.";
                }
                else
                {
                    string key = param as string;
                    HomeViewMode parsed;
                    if (!string.IsNullOrWhiteSpace(key) && Enum.TryParse(key, true, out parsed))
                    {
                        SelectedHomeViewMode = parsed;
                        SaveMessage = "Вид главного экрана обновлён.";
                    }
                }
            });
            SetAnimationSpeedCommand = new RelayCommand(param =>
            {
                if (param is AnimationSpeed)
                {
                    SelectedAnimationSpeed = (AnimationSpeed)param;
                }
            });

            RefreshCacheStats();
        }

        private static string NormalizeKey(string raw, string fallback)
        {
            string cleaned = (raw ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cleaned))
            {
                return fallback;
            }
            return cleaned.Length > 1 ? cleaned.Substring(0, 1) : cleaned;
        }

        public void AddBlacklistTag(object parameter)
        {
            string raw = (parameter as string) ?? NewBlacklistTag;
            string cleaned = (raw ?? string.Empty).Trim().TrimStart('-').ToLowerInvariant();
            if (string.IsNullOrEmpty(cleaned))
            {
                return;
            }
            bool exists = BlacklistedTags.Any(t => string.Equals(t, cleaned, StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                BlacklistedTags.Add(cleaned);
                _settings.BlacklistedTags = BlacklistedTags;
                SaveQuietly();
                RaiseBlacklistChanged();
                RaiseFeedback("В чёрный список: " + cleaned);
            }
            if (parameter == null)
            {
                NewBlacklistTag = string.Empty;
            }
        }

        public void RemoveBlacklistTag(object parameter)
        {
            string tag = parameter as string;
            if (string.IsNullOrWhiteSpace(tag))
            {
                return;
            }
            if (BlacklistedTags.Remove(tag))
            {
                _settings.BlacklistedTags = BlacklistedTags;
                SaveQuietly();
                RaiseBlacklistChanged();
                RaiseFeedback("Убрано из чёрного списка: " + tag);
            }
        }

        public void RefreshCacheStats()
        {
            long img = MediaCacheService.GetImageCacheSizeBytes();
            long vid = MediaCacheService.GetVideoCacheSizeBytes();
            long pinned = MediaCacheService.GetPinnedVideosSizeBytes();
            ImageCacheSizeText = MediaCacheService.FormatBytes(img);
            VideoCacheSizeText = MediaCacheService.FormatBytes(Math.Max(0L, vid - pinned));
            PinnedCacheSizeText = MediaCacheService.FormatBytes(pinned);
            CacheSummaryText = "Всего: " + MediaCacheService.FormatBytes(img + vid);
        }

        private void ClearOldVideos()
        {
            int removed = MediaCacheService.DeleteOldCachedVideos(7);
            RefreshCacheStats();
            Action handler = CacheCleared;
            if (handler != null)
            {
                handler();
            }
            RaiseFeedback(removed > 0
                ? ("Удалено старых видео (>7 дней): " + removed + ". Закреплённые сохранены.")
                : "Видео старше 7 дней не найдено.");
        }

        private void ClearCache()
        {
            FastImageConverter.ClearMemoryCache();
            int removed = MediaCacheService.ClearDiskCaches(true);
            RefreshCacheStats();
            Action handler = CacheCleared;
            if (handler != null)
            {
                handler();
            }
            RaiseFeedback("Кэш очищен (" + removed + " файлов). Закреплённые, лайки и история сохранены.");
        }

        private void RandomizeTheme()
        {
            AppTheme[] themes = (AppTheme[])Enum.GetValues(typeof(AppTheme));
            AppTheme next = themes[_rng.Next(themes.Length)];
            if (themes.Length > 1 && next == SelectedTheme)
            {
                next = themes[(Array.IndexOf(themes, next) + 1) % themes.Length];
            }
            SelectedTheme = next;
            CornerRadius = _rng.Next(4, 19);
            SoundEffectService.Play(UiSoundKind.Random);
            RaiseFeedback("Случайная тема: " + next + " · радиус " + CornerRadius + "px");
        }

        private void RaiseFeedback(string msg)
        {
            Action<string> handler = FeedbackMessage;
            if (handler != null)
            {
                handler(msg);
            }
        }

        private void RaiseBlacklistChanged()
        {
            Action handler = BlacklistChanged;
            if (handler != null)
            {
                handler();
            }
        }

        private void SubscribeCardFields()
        {
            foreach (CardFieldConfig field in CardFields)
            {
                field.PropertyChanged += (s, e) =>
                {
                    SaveQuietly();
                    NotifyFieldsChanged();
                };
            }
        }

        private void AddField()
        {
            string label = (NewFieldLabel ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(label))
            {
                SaveMessage = "Введите название поля.";
                return;
            }

            CardFieldConfig field = new CardFieldConfig(
                CardFieldKey.Custom,
                label,
                true,
                (NewFieldValue ?? string.Empty).Trim());

            field.PropertyChanged += (s, e) =>
            {
                SaveQuietly();
                NotifyFieldsChanged();
            };

            CardFields.Add(field);
            NewFieldLabel = string.Empty;
            NewFieldValue = string.Empty;
            SaveQuietly();
            NotifyFieldsChanged();
            SaveMessage = "Поле добавлено: " + label;
        }

        private void RemoveField(object parameter)
        {
            CardFieldConfig target = parameter as CardFieldConfig;
            if (target == null)
            {
                return;
            }
            if (CardFields.Contains(target))
            {
                CardFields.Remove(target);
                SaveQuietly();
                NotifyFieldsChanged();
                SaveMessage = "Поле удалено.";
            }
        }

        private void SaveExplicitly()
        {
            _settings.CardFields = CardFields;
            _settingsService.Save(_settings);
            NotifyFieldsChanged();
            SaveMessage = "Настройки сохранены.";
        }

        private void SaveQuietly()
        {
            _settings.CardFields = CardFields;
            _settingsService.Save(_settings);
        }

        private void NotifyAppearanceChanged()
        {
            if (_onAppearanceChanged != null)
            {
                _onAppearanceChanged();
            }
        }

        private void NotifyFieldsChanged()
        {
            if (_onFieldsChanged != null)
            {
                _onFieldsChanged();
            }
        }

        private void UpdateSelectedThemeFlags()
        {
            if (ThemeOptions == null)
            {
                return;
            }
            foreach (ThemeOption option in ThemeOptions)
            {
                option.IsSelected = option.Value == _selectedTheme;
            }
        }

        private void UpdateSelectedViewModeFlags()
        {
            if (HomeViewModeOptions == null)
            {
                return;
            }
            foreach (HomeViewModeOption option in HomeViewModeOptions)
            {
                option.IsSelected = option.Value == _selectedHomeViewMode;
            }
        }

        private void UpdateSelectedAnimationSpeedFlags()
        {
            if (AnimationSpeedOptions == null)
            {
                return;
            }
            foreach (AnimationSpeedOption option in AnimationSpeedOptions)
            {
                option.IsSelected = option.Value == _selectedAnimationSpeed;
            }
        }
    }
}
