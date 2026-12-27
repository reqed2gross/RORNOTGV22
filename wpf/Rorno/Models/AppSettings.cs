using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace Rorno.Models
{
    public class CardFieldConfig : INotifyPropertyChanged
    {
        private string _id;
        private string _label;
        private CardFieldKey _fieldKey;
        private bool _isEnabled;
        private string _customValue;

        public string Id
        {
            get { return _id; }
            set { SetField(ref _id, value); }
        }

        public string Label
        {
            get { return _label; }
            set { SetField(ref _label, value); }
        }

        public CardFieldKey FieldKey
        {
            get { return _fieldKey; }
            set
            {
                if (_fieldKey == value)
                {
                    return;
                }
                SetField(ref _fieldKey, value);
                PropertyChangedEventHandler handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this, new PropertyChangedEventArgs(nameof(IsCustom)));
                }
            }
        }

        [JsonIgnore]
        public bool IsCustom
        {
            get { return _fieldKey == CardFieldKey.Custom; }
        }

        public bool IsEnabled
        {
            get { return _isEnabled; }
            set { SetField(ref _isEnabled, value); }
        }

        public string CustomValue
        {
            get { return _customValue; }
            set { SetField(ref _customValue, value); }
        }

        public CardFieldConfig()
        {
            _id = Guid.NewGuid().ToString("N");
            _label = string.Empty;
            _fieldKey = CardFieldKey.Custom;
            _isEnabled = true;
            _customValue = string.Empty;
        }

        public CardFieldConfig(CardFieldKey fieldKey, string label, bool isEnabled, string customValue = "")
        {
            _id = Guid.NewGuid().ToString("N");
            _fieldKey = fieldKey;
            _label = label;
            _isEnabled = isEnabled;
            _customValue = customValue ?? string.Empty;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void SetField<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(storage, value))
            {
                return;
            }
            storage = value;
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public class SearchPreset
    {
        public string Name { get; set; }
        public string Tags { get; set; }
        public MediaCategory Category { get; set; }
        public SortMode SortMode { get; set; }

        public SearchPreset()
        {
            Name = string.Empty;
            Tags = string.Empty;
            Category = MediaCategory.All;
            SortMode = SortMode.Newest;
        }

        public SearchPreset(string name, string tags, MediaCategory category, SortMode sortMode)
        {
            Name = name ?? string.Empty;
            Tags = tags ?? string.Empty;
            Category = category;
            SortMode = sortMode;
        }
    }

    public class AchievementItem : INotifyPropertyChanged
    {
        private bool _isUnlocked;

        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Badge { get; set; }

        public bool IsUnlocked
        {
            get { return _isUnlocked; }
            set
            {
                if (_isUnlocked == value)
                {
                    return;
                }
                _isUnlocked = value;
                PropertyChangedEventHandler handler = PropertyChanged;
                if (handler != null)
                {
                    handler(this, new PropertyChangedEventArgs(nameof(IsUnlocked)));
                }
            }
        }

        public AchievementItem(string id, string title, string description, string badge, bool isUnlocked)
        {
            Id = id;
            Title = title;
            Description = description;
            Badge = badge;
            _isUnlocked = isUnlocked;
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public class MediaCollection : INotifyPropertyChanged
    {
        private string _id;
        private string _name;

        public string Id
        {
            get { return _id; }
            set { SetField(ref _id, value); }
        }

        public string Name
        {
            get { return _name; }
            set { SetField(ref _name, value); }
        }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<long> PostIds { get; set; }

        [JsonIgnore]
        public int ItemCount
        {
            get { return PostIds != null ? PostIds.Count : 0; }
        }

        public MediaCollection()
        {
            _id = Guid.NewGuid().ToString("N");
            _name = string.Empty;
            PostIds = new ObservableCollection<long>();
        }

        public MediaCollection(string name)
        {
            _id = Guid.NewGuid().ToString("N");
            _name = (name ?? string.Empty).Trim();
            PostIds = new ObservableCollection<long>();
        }

        public void NotifyCountChanged()
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(nameof(ItemCount)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void SetField<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(storage, value))
            {
                return;
            }
            storage = value;
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public class AppSettings
    {
        public string LastUserLogin { get; set; }
        public string PinHash { get; set; }
        public bool RememberSession { get; set; }
        public string ApiUserId { get; set; }
        public string ProtectedApiKey { get; set; }
        public string DownloadFolder { get; set; }
        public bool SkipHistory { get; set; }
        public int DefaultLimit { get; set; }
        public int DefaultPages { get; set; }
        public AppTheme Theme { get; set; }
        public string AppFont { get; set; }
        public double CornerRadius { get; set; }
        public AnimationSpeed AnimationSpeed { get; set; }
        public bool BlurEnabled { get; set; }
        public bool BlurPhotos { get; set; }
        public bool BlurVideos { get; set; }
        public double BlurRadius { get; set; }
        public bool PerformanceMode { get; set; }
        public HomeViewMode HomeViewMode { get; set; }
        public SortMode DefaultSortMode { get; set; }
        public MediaCategory DefaultMediaCategory { get; set; }

        // Playback, Speed & Downloads
        public double DefaultVideoVolume { get; set; }
        public int MaxDownloadSizeMb { get; set; }
        public PreviewQualityMode PreviewQuality { get; set; }
        public bool ViewerLoadFastSample { get; set; }
        public VideoStreamQuality PreferredVideoQuality { get; set; }
        public int MaxVideoCacheMb { get; set; }
        public int PlaylistPreloadCount { get; set; }
        public bool EnableTurboStream { get; set; }
        public bool AutoPlayNextVideo { get; set; }
        public bool EnableDirectMp4Streaming { get; set; }
        public bool EnableAutoPauseOnDeactivate { get; set; }
        public bool EnableInfiniteScroll { get; set; }

        // Visuals & Fun Extras
        public bool EnableRadialBlur { get; set; }
        public bool EnableDynamicTabAccent { get; set; }
        public bool EnableAmbilight { get; set; }
        public bool EnableLikeParticles { get; set; }
        public bool EnableUiSounds { get; set; }
        public bool EnableVignette { get; set; }

        // Custom Hotkeys
        public string HotKeyLike { get; set; }
        public string HotKeyDownload { get; set; }
        public string HotKeyBlur { get; set; }
        public string HotKeyCinema { get; set; }
        public string HotKeyPanic { get; set; }
        public string HotKeyRandom { get; set; }
        public string HotKeyTechInfo { get; set; }
        public string HotKeyQueue { get; set; }
        public int AdaptiveCardMinWidth { get; set; }
        public bool AutoCleanupCache { get; set; }

        // System Tray, Privacy & Background Mode
        public bool MinimizeToTrayOnClose { get; set; }
        public bool DisguiseModeEnabled { get; set; }
        public bool LockOnWindowsSessionLock { get; set; }
        public bool LockOnWindowsSuspend { get; set; }
        public string HotKeyGlobalLock { get; set; }
        public string HotKeyToggleTrayIcon { get; set; }
        public int DownloadSpeedLimitKbps { get; set; }
        public int CacheCleanupIntervalMinutes { get; set; }
        public bool AutoIndexLocalFiles { get; set; }
        public bool TrayBalloonNotifications { get; set; }

        // Counters for Achievements
        public int TotalViewsCount { get; set; }
        public int TotalDeletesCount { get; set; }
        public int NightViewsCount { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<CardFieldConfig> CardFields { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<string> SearchHistory { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<string> BlacklistedTags { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<SearchPreset> SearchPresets { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<string> UnlockedAchievements { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<MediaCollection> Collections { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<string> PinnedVideoUrls { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<DownloadHistoryEntry> DownloadHistory { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<LayoutPreset> LayoutPresets { get; set; }

        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<PinnedSearchItem> PinnedSearches { get; set; }

        [JsonIgnore]
        public string ApiKeyPlain { get; set; }

        public AppSettings()
        {
            LastUserLogin = string.Empty;
            PinHash = string.Empty;
            RememberSession = false;
            ApiUserId = string.Empty;
            ProtectedApiKey = string.Empty;
            ApiKeyPlain = string.Empty;
            DownloadFolder = string.Empty;
            SkipHistory = true;
            DefaultLimit = 24;
            DefaultPages = 1;
            Theme = AppTheme.Oled;
            AppFont = "Segoe UI";
            CornerRadius = 10.0;
            AnimationSpeed = AnimationSpeed.Smooth;
            BlurEnabled = true;
            BlurPhotos = true;
            BlurVideos = true;
            BlurRadius = 25.0;
            PerformanceMode = false;
            HomeViewMode = HomeViewMode.Grid;
            DefaultSortMode = SortMode.Newest;
            DefaultMediaCategory = MediaCategory.All;

            DefaultVideoVolume = 0.35;
            MaxDownloadSizeMb = 0;
            PreviewQuality = PreviewQualityMode.Fast;
            ViewerLoadFastSample = true;
            PreferredVideoQuality = VideoStreamQuality.P1080;
            MaxVideoCacheMb = 1536;
            PlaylistPreloadCount = 2;
            EnableTurboStream = false;
            AutoPlayNextVideo = false;
            EnableDirectMp4Streaming = false;
            EnableAutoPauseOnDeactivate = true;
            EnableInfiniteScroll = false;

            EnableRadialBlur = true;
            EnableDynamicTabAccent = true;
            EnableAmbilight = true;
            EnableLikeParticles = true;
            EnableUiSounds = false;
            EnableVignette = true;

            HotKeyLike = "L";
            HotKeyDownload = "D";
            HotKeyBlur = "B";
            HotKeyCinema = "F";
            HotKeyPanic = "H";
            HotKeyRandom = "R";
            HotKeyTechInfo = "I";
            HotKeyQueue = "Q";
            AdaptiveCardMinWidth = 260;
            AutoCleanupCache = true;

            MinimizeToTrayOnClose = true;
            DisguiseModeEnabled = false;
            LockOnWindowsSessionLock = true;
            LockOnWindowsSuspend = true;
            HotKeyGlobalLock = "Ctrl+Alt+L";
            HotKeyToggleTrayIcon = "Ctrl+Alt+H";
            DownloadSpeedLimitKbps = 0;
            CacheCleanupIntervalMinutes = 30;
            AutoIndexLocalFiles = true;
            TrayBalloonNotifications = true;

            TotalViewsCount = 0;
            TotalDeletesCount = 0;
            NightViewsCount = 0;

            CardFields = CreateDefaultCardFields();
            SearchHistory = new ObservableCollection<string>();
            BlacklistedTags = new ObservableCollection<string>();
            SearchPresets = new ObservableCollection<SearchPreset>
            {
                new SearchPreset("Топ видео", "video", MediaCategory.Video, SortMode.Popular),
                new SearchPreset("Лучшие фото", "", MediaCategory.Photo, SortMode.MostLiked)
            };
            UnlockedAchievements = new ObservableCollection<string>();
            Collections = new ObservableCollection<MediaCollection>();
            PinnedVideoUrls = new ObservableCollection<string>();
            DownloadHistory = new ObservableCollection<DownloadHistoryEntry>();
            LayoutPresets = new ObservableCollection<LayoutPreset>();
            PinnedSearches = new ObservableCollection<PinnedSearchItem>();
        }

        public static ObservableCollection<CardFieldConfig> CreateDefaultCardFields()
        {
            return new ObservableCollection<CardFieldConfig>
            {
                new CardFieldConfig(CardFieldKey.Owner, "Автор", true),
                new CardFieldConfig(CardFieldKey.Score, "Рейтинг", true),
                new CardFieldConfig(CardFieldKey.Resolution, "Размер", true),
                new CardFieldConfig(CardFieldKey.Rating, "Тип", false),
                new CardFieldConfig(CardFieldKey.CreatedAt, "Дата", false)
            };
        }
    }
}
