using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.ViewModels
{
    public class CollectionMembershipItem : ObservableObject
    {
        private bool _isMember;
        private int _itemCount;

        public string Id { get; set; }
        public string Name { get; set; }

        public bool IsMember
        {
            get { return _isMember; }
            set { SetProperty(ref _isMember, value); }
        }

        public int ItemCount
        {
            get { return _itemCount; }
            set { SetProperty(ref _itemCount, value); }
        }
    }

    public class MainViewModel : ObservableObject
    {
        private readonly JsonSettingsService _settingsService;
        private readonly SqliteStorageService _storageService;
        private readonly AppSettings _settings;
        private readonly NavigationService _navigationService;
        private readonly DispatcherTimer _toastTimer;
        private readonly DispatcherTimer _globalToastTimer;
        private readonly DispatcherTimer _achievementTimer;
        private readonly Random _rng = new Random();

        private AppTab _activeTab;
        private string _likedSearch;
        private MediaTypeFilter _likedFilter;
        private int _likedMinStars;
        private string _savedSearch;
        private string _pinnedSearch;
        private SavedSortMode _savedSortMode;
        private string _downloadFolder;
        private string _diskFreeSpaceText;
        private string _libraryStatsText;
        private PostItem _viewerPost;
        private int _viewerIndex = -1;
        private string _viewerToastText;
        private string _globalToastText;
        private Action _globalToastUndoAction;
        private bool _isCinemaMode;
        private bool _isTransferActive;
        private double _bottomProgressPercent;
        private string _activeSpeedText;
        private Brush _ambilightBrush;
        private bool _achievementToastVisible;
        private string _achievementToastTitle;
        private string _achievementToastDesc;
        private string _selectedCollectionId = string.Empty;
        private string _newCollectionName = string.Empty;

        public HomeViewModel Home { get; private set; }
        public SettingsViewModel Settings { get; private set; }

        public ObservableCollection<PostItem> LikedPosts { get; private set; }
        public ObservableCollection<PostItem> SavedPosts { get; private set; }
        public ObservableCollection<PostItem> PinnedPosts { get; private set; }
        public ObservableCollection<AchievementItem> Achievements { get; private set; }
        public ObservableCollection<MediaCollection> Collections { get; private set; }
        public ObservableCollection<CollectionMembershipItem> ViewerCollectionItems { get; private set; }

        public ICollectionView FilteredLikedView { get; private set; }
        public ICollectionView FilteredSavedView { get; private set; }
        public ICollectionView FilteredPinnedView { get; private set; }

        public AppTab ActiveTab
        {
            get { return _activeTab; }
            set
            {
                if (SetProperty(ref _activeTab, value))
                {
                    _navigationService.NavigateTo(value);
                    RaisePropertyChanged(nameof(IsHomeActive));
                    RaisePropertyChanged(nameof(IsLikedActive));
                    RaisePropertyChanged(nameof(IsSavedActive));
                    RaisePropertyChanged(nameof(IsPinnedActive));
                    RaisePropertyChanged(nameof(IsSettingsActive));
                    RaisePropertyChanged(nameof(IsPersonalizeActive));
                    ApplyDynamicTabAccent();
                    SoundEffectService.Play(UiSoundKind.Tab);
                }
            }
        }

        public bool IsHomeActive { get { return _activeTab == AppTab.TabHome; } }
        public bool IsLikedActive { get { return _activeTab == AppTab.TabLiked; } }
        public bool IsSavedActive { get { return _activeTab == AppTab.TabSaved; } }
        public bool IsPinnedActive { get { return _activeTab == AppTab.TabPinned; } }
        public bool IsSettingsActive { get { return _activeTab == AppTab.TabSettings; } }
        public bool IsPersonalizeActive { get { return _activeTab == AppTab.TabPersonalize; } }

        public int HomeCount { get { return Home.Posts.Count; } }
        public int LikedCount { get { return LikedPosts.Count; } }
        public int SavedCount { get { return SavedPosts.Count; } }
        public int PinnedCount { get { return PinnedPosts.Count; } }
        public bool HasPinnedPosts { get { return PinnedPosts.Count > 0; } }
        public bool IsPinnedEmpty { get { return PinnedPosts.Count == 0; } }

        public string PinnedSearch
        {
            get { return _pinnedSearch; }
            set
            {
                if (SetProperty(ref _pinnedSearch, value))
                {
                    FilteredPinnedView.Refresh();
                }
            }
        }

        public string LikedSearch
        {
            get { return _likedSearch; }
            set
            {
                if (SetProperty(ref _likedSearch, value))
                {
                    FilteredLikedView.Refresh();
                }
            }
        }

        public MediaTypeFilter LikedFilter
        {
            get { return _likedFilter; }
            set
            {
                if (SetProperty(ref _likedFilter, value))
                {
                    RaisePropertyChanged(nameof(IsLikedFilterAll));
                    RaisePropertyChanged(nameof(IsLikedFilterPhoto));
                    RaisePropertyChanged(nameof(IsLikedFilterVideo));
                    FilteredLikedView.Refresh();
                }
            }
        }

        public bool IsLikedFilterAll { get { return _likedFilter == MediaTypeFilter.All; } }
        public bool IsLikedFilterPhoto { get { return _likedFilter == MediaTypeFilter.Photo; } }
        public bool IsLikedFilterVideo { get { return _likedFilter == MediaTypeFilter.Video; } }

        public int LikedMinStars
        {
            get { return _likedMinStars; }
            set
            {
                if (SetProperty(ref _likedMinStars, Math.Max(0, Math.Min(5, value))))
                {
                    RaisePropertyChanged(nameof(IsLikedStars0));
                    RaisePropertyChanged(nameof(IsLikedStars3));
                    RaisePropertyChanged(nameof(IsLikedStars4));
                    RaisePropertyChanged(nameof(IsLikedStars5));
                    FilteredLikedView.Refresh();
                }
            }
        }

        public bool IsLikedStars0 { get { return _likedMinStars == 0; } }
        public bool IsLikedStars3 { get { return _likedMinStars == 3; } }
        public bool IsLikedStars4 { get { return _likedMinStars == 4; } }
        public bool IsLikedStars5 { get { return _likedMinStars == 5; } }

        public string SelectedCollectionId
        {
            get { return _selectedCollectionId; }
            set
            {
                string next = value ?? string.Empty;
                if (SetProperty(ref _selectedCollectionId, next))
                {
                    RaisePropertyChanged(nameof(IsAllCollectionsSelected));
                    FilteredLikedView.Refresh();
                }
            }
        }

        public bool IsAllCollectionsSelected
        {
            get { return string.IsNullOrEmpty(_selectedCollectionId); }
        }

        public bool HasCollections
        {
            get { return Collections != null && Collections.Count > 0; }
        }

        public string NewCollectionName
        {
            get { return _newCollectionName; }
            set { SetProperty(ref _newCollectionName, value); }
        }

        public string SavedSearch
        {
            get { return _savedSearch; }
            set
            {
                if (SetProperty(ref _savedSearch, value))
                {
                    FilteredSavedView.Refresh();
                }
            }
        }

        public SavedSortMode SelectedSavedSort
        {
            get { return _savedSortMode; }
            set
            {
                if (SetProperty(ref _savedSortMode, value))
                {
                    RaisePropertyChanged(nameof(IsSavedSortNewest));
                    RaisePropertyChanged(nameof(IsSavedSortSizeDesc));
                    RaisePropertyChanged(nameof(IsSavedSortSizeAsc));
                    RaisePropertyChanged(nameof(IsSavedSortRating));
                    ApplySavedSort();
                }
            }
        }

        public bool IsSavedSortNewest { get { return _savedSortMode == SavedSortMode.Newest; } }
        public bool IsSavedSortSizeDesc { get { return _savedSortMode == SavedSortMode.SizeDesc; } }
        public bool IsSavedSortSizeAsc { get { return _savedSortMode == SavedSortMode.SizeAsc; } }
        public bool IsSavedSortRating { get { return _savedSortMode == SavedSortMode.RatingDesc; } }

        public string DownloadFolder
        {
            get { return _downloadFolder; }
            set
            {
                if (SetProperty(ref _downloadFolder, value))
                {
                    _settings.DownloadFolder = value;
                    _settingsService.Save(_settings);
                    RefreshDiskFreeSpace();
                }
            }
        }

        public string DiskFreeSpaceText
        {
            get { return _diskFreeSpaceText; }
            set { SetProperty(ref _diskFreeSpaceText, value); }
        }

        public string LibraryStatsText
        {
            get { return _libraryStatsText; }
            set { SetProperty(ref _libraryStatsText, value); }
        }

        public string GlobalToastText
        {
            get { return _globalToastText; }
            set
            {
                if (SetProperty(ref _globalToastText, value))
                {
                    RaisePropertyChanged(nameof(HasGlobalToast));
                }
            }
        }

        public bool HasGlobalToast { get { return !string.IsNullOrWhiteSpace(_globalToastText); } }
        public bool HasToastUndo { get { return _globalToastUndoAction != null; } }

        public bool IsCinemaMode
        {
            get { return _isCinemaMode; }
            set
            {
                if (SetProperty(ref _isCinemaMode, value))
                {
                    RaisePropertyChanged(nameof(IsViewerHudVisible));
                }
            }
        }

        public bool IsViewerHudVisible { get { return IsViewerOpen && !_isCinemaMode; } }

        public bool IsTransferActive
        {
            get { return _isTransferActive; }
            set { SetProperty(ref _isTransferActive, value); }
        }

        public double BottomProgressPercent
        {
            get { return _bottomProgressPercent; }
            set { SetProperty(ref _bottomProgressPercent, Math.Max(0.0, Math.Min(100.0, value))); }
        }

        public string ActiveSpeedText
        {
            get { return _activeSpeedText; }
            set { SetProperty(ref _activeSpeedText, value); }
        }

        public Brush AmbilightBrush
        {
            get { return _ambilightBrush; }
            set { SetProperty(ref _ambilightBrush, value); }
        }

        public bool AchievementToastVisible
        {
            get { return _achievementToastVisible; }
            set { SetProperty(ref _achievementToastVisible, value); }
        }

        public string AchievementToastTitle
        {
            get { return _achievementToastTitle; }
            set { SetProperty(ref _achievementToastTitle, value); }
        }

        public string AchievementToastDesc
        {
            get { return _achievementToastDesc; }
            set { SetProperty(ref _achievementToastDesc, value); }
        }

        public PostItem ViewerPost
        {
            get { return _viewerPost; }
            private set
            {
                if (SetProperty(ref _viewerPost, value))
                {
                    RaisePropertyChanged(nameof(IsViewerOpen));
                    RaisePropertyChanged(nameof(IsViewerHudVisible));
                    RaisePropertyChanged(nameof(IsViewerPhoto));
                    RaisePropertyChanged(nameof(IsViewerVideo));
                    RaisePropertyChanged(nameof(ViewerCounterText));
                    RaisePropertyChanged(nameof(ViewerMediaSource));
                    RaisePropertyChanged(nameof(ViewerPhotoQualityLabel));
                    RaisePropertyChanged(nameof(ViewerPhotoQualityTooltip));
                    RaisePropertyChanged(nameof(IsViewerVideoPinned));
                    RaisePropertyChanged(nameof(ViewerPinLabel));
                    RaisePropertyChanged(nameof(ViewerPinTooltip));
                    RefreshViewerCollectionItems();
                    UpdateAmbilightForViewerPost();
                }
            }
        }

        public bool IsViewerVideoPinned
        {
            get
            {
                if (_viewerPost == null || !_viewerPost.IsVideo)
                {
                    return false;
                }
                string url = _viewerPost.ResolveVideoUrl(MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality));
                return MediaCacheService.IsVideoPinned(url);
            }
        }

        public string ViewerPinLabel
        {
            get { return IsViewerVideoPinned ? "Закреплено" : "Закрепить"; }
        }

        public string ViewerPinTooltip
        {
            get
            {
                return IsViewerVideoPinned
                    ? "Видео закреплено в кэше и не будет удалено при автоочистке"
                    : "Закрепить видео в кэше (защита от автоочистки и удаления старше 7 дней)";
            }
        }

        public string ViewerToastText
        {
            get { return _viewerToastText; }
            set
            {
                if (SetProperty(ref _viewerToastText, value))
                {
                    RaisePropertyChanged(nameof(HasViewerToast));
                }
            }
        }

        public bool HasViewerToast { get { return !string.IsNullOrWhiteSpace(_viewerToastText); } }

        public bool IsViewerOpen { get { return _viewerPost != null; } }
        public bool IsViewerPhoto { get { return _viewerPost != null && !_viewerPost.IsVideo; } }
        public bool IsViewerVideo { get { return _viewerPost != null && _viewerPost.IsVideo; } }

        public string ViewerMediaSource
        {
            get
            {
                if (_viewerPost == null)
                {
                    return string.Empty;
                }
                if (!string.IsNullOrWhiteSpace(_viewerPost.LocalPath) && File.Exists(_viewerPost.LocalPath))
                {
                    return _viewerPost.LocalPath;
                }
                if (_viewerPost.IsVideo)
                {
                    VideoStreamQuality effQuality = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
                    string resolvedVideo = _viewerPost.ResolveVideoUrl(effQuality);
                    if (!string.IsNullOrWhiteSpace(resolvedVideo))
                    {
                        return resolvedVideo;
                    }
                }
                if (!_viewerPost.IsVideo && (_settings.ViewerLoadFastSample || _settings.EnableTurboStream) && !string.IsNullOrWhiteSpace(_viewerPost.SampleUrl))
                {
                    return _viewerPost.SampleUrl;
                }
                if (!string.IsNullOrWhiteSpace(_viewerPost.FileUrl))
                {
                    return _viewerPost.FileUrl;
                }
                return _viewerPost.PreviewUrl ?? string.Empty;
            }
        }

        public string ViewerPhotoQualityLabel
        {
            get
            {
                if (_viewerPost != null && !string.IsNullOrWhiteSpace(_viewerPost.LocalPath) && File.Exists(_viewerPost.LocalPath))
                {
                    return "Файл";
                }
                return _settings.ViewerLoadFastSample ? "Сжато" : "Оригинал";
            }
        }

        public string ViewerPhotoQualityTooltip
        {
            get
            {
                return _settings.ViewerLoadFastSample
                    ? "Быстрая копия (Sample). Нажмите, чтобы загрузить оригинал"
                    : "Полный оригинал. Нажмите, чтобы открывать сжатую копию быстрее";
            }
        }

        public string ViewerCounterText
        {
            get
            {
                IList<PostItem> list = GetActiveFeedList();
                if (list == null || list.Count == 0 || _viewerIndex < 0)
                {
                    return string.Empty;
                }
                return (_viewerIndex + 1) + " / " + list.Count;
            }
        }

        public ICommand SetLikedFilterCommand { get; private set; }
        public ICommand SetLikedMinStarsCommand { get; private set; }
        public ICommand SetSavedSortCommand { get; private set; }
        public ICommand SetPostRatingCommand { get; private set; }
        public ICommand ChooseDownloadFolderCommand { get; private set; }
        public ICommand OpenDownloadFolderCommand { get; private set; }
        public ICommand DeleteSavedPostPermanentlyCommand { get; private set; }
        public ICommand CleanMissingSavedCommand { get; private set; }
        public ICommand OpenOriginalInBrowserCommand { get; private set; }
        public ICommand OpenViewerCommand { get; private set; }
        public ICommand CloseViewerCommand { get; private set; }
        public ICommand PrevViewerPostCommand { get; private set; }
        public ICommand NextViewerPostCommand { get; private set; }
        public ICommand PickRandomPostCommand { get; private set; }
        public ICommand UndoToastCommand { get; private set; }
        public ICommand BlacklistViewerTagCommand { get; private set; }
        public ICommand ToggleCinemaModeCommand { get; private set; }
        public ICommand ToggleViewerPhotoQualityCommand { get; private set; }
        public ICommand SetPreviewQualityCommand { get; private set; }
        public ICommand TogglePinViewerVideoCommand { get; private set; }
        public ICommand SelectCollectionCommand { get; private set; }
        public ICommand CreateCollectionCommand { get; private set; }
        public ICommand DeleteCollectionCommand { get; private set; }
        public ICommand ToggleViewerPostInCollectionCommand { get; private set; }

        public MainViewModel(
            JsonSettingsService settingsService,
            SqliteStorageService storageService,
            Rule34Client apiClient,
            NavigationService navigationService,
            AppSettings settings)
        {
            _settingsService = settingsService;
            _storageService = storageService;
            _navigationService = navigationService;
            _settings = settings;

            _activeTab = AppTab.TabHome;
            _likedSearch = string.Empty;
            _likedFilter = MediaTypeFilter.All;
            _likedMinStars = 0;
            _savedSearch = string.Empty;
            _pinnedSearch = string.Empty;
            _savedSortMode = SavedSortMode.Newest;
            _downloadFolder = settings.DownloadFolder ?? string.Empty;
            _diskFreeSpaceText = "Диск: —";
            _libraryStatsText = string.Empty;
            _viewerToastText = string.Empty;
            _globalToastText = string.Empty;
            _activeSpeedText = string.Empty;
            _ambilightBrush = CreateAmbilightBrush(Color.FromRgb(255, 107, 0));

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                ViewerToastText = string.Empty;
            };

            _globalToastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3600) };
            _globalToastTimer.Tick += (s, e) =>
            {
                _globalToastTimer.Stop();
                GlobalToastText = string.Empty;
                _globalToastUndoAction = null;
                RaisePropertyChanged(nameof(HasToastUndo));
            };

            _achievementTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(4200) };
            _achievementTimer.Tick += (s, e) =>
            {
                _achievementTimer.Stop();
                AchievementToastVisible = false;
            };

            LikedPosts = new ObservableCollection<PostItem>();
            SavedPosts = new ObservableCollection<PostItem>();
            PinnedPosts = new ObservableCollection<PostItem>();
            Achievements = BuildAchievementsList();
            if (_settings.Collections == null)
            {
                _settings.Collections = new ObservableCollection<MediaCollection>();
            }
            if (_settings.PinnedVideoUrls == null)
            {
                _settings.PinnedVideoUrls = new ObservableCollection<string>();
            }
            Collections = _settings.Collections;
            Collections.CollectionChanged += (s, e) => RaisePropertyChanged(nameof(HasCollections));
            ViewerCollectionItems = new ObservableCollection<CollectionMembershipItem>();

            Home = new HomeViewModel(
                apiClient,
                storageService,
                settingsService,
                settings,
                ReloadLibrary);

            Home.ActionFeedback += msg => ShowGlobalToast(msg, null);
            Home.UndoableFeedback += (msg, undo) => ShowGlobalToast(msg, undo);
            Home.RequestSwitchToHome += () =>
            {
                CloseViewer();
                ActiveTab = AppTab.TabHome;
            };
            Home.Posts.CollectionChanged += (s, e) => RaisePropertyChanged(nameof(HomeCount));

            Settings = new SettingsViewModel(
                settingsService,
                settings,
                OnAppearanceChanged,
                RebuildAllMetaChips);
            Settings.FeedbackMessage += msg => ShowGlobalToast(msg, null);
            Settings.BlacklistChanged += () => Home.ApplyBlacklistFilter();
            Settings.QualityChanged += () =>
            {
                Home.RefreshVisiblePreviews();
                RaisePropertyChanged(nameof(ViewerMediaSource));
                RaisePropertyChanged(nameof(ViewerPhotoQualityLabel));
                RaisePropertyChanged(nameof(ViewerPhotoQualityTooltip));
            };
            Settings.VideoQualityChanged += q =>
            {
                RaisePropertyChanged(nameof(ViewerMediaSource));
                RaisePropertyChanged(nameof(IsViewerVideoPinned));
                RaisePropertyChanged(nameof(ViewerPinLabel));
                Home.RefreshAllCacheStates();
            };
            Settings.CacheCleared += () =>
            {
                Home.RefreshAllCacheStates();
                SyncCollectionPostsCacheState();
            };

            MediaCacheService.TransferStatusChanged += (s, args) =>
            {
                Application app = Application.Current;
                if (app == null)
                {
                    return;
                }
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    IsTransferActive = args.IsActive;
                    BottomProgressPercent = args.ProgressPercent;
                    ActiveSpeedText = args.SpeedText;
                }));
            };

            MediaCacheService.VideoCacheProgressChanged += (url, percent, isCompleted) =>
            {
                Application app = Application.Current;
                if (app == null || string.IsNullOrWhiteSpace(url))
                {
                    return;
                }
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ApplyVideoCacheProgress(url, percent, isCompleted);
                }));
            };

            MediaCacheService.VideoSizeDiscovered += (url, totalBytes) =>
            {
                Application app = Application.Current;
                if (app == null || string.IsNullOrWhiteSpace(url) || totalBytes <= 0L)
                {
                    return;
                }
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ApplyVideoSizeDiscovered(url, totalBytes);
                }));
            };

            FilteredLikedView = CollectionViewSource.GetDefaultView(LikedPosts);
            FilteredLikedView.Filter = FilterLikedPost;

            FilteredSavedView = CollectionViewSource.GetDefaultView(SavedPosts);
            FilteredSavedView.Filter = FilterSavedPost;

            FilteredPinnedView = CollectionViewSource.GetDefaultView(PinnedPosts);
            FilteredPinnedView.Filter = FilterPinnedPost;

            SetLikedFilterCommand = new RelayCommand(param =>
            {
                string key = param as string;
                if (string.Equals(key, "Photo", StringComparison.OrdinalIgnoreCase))
                {
                    LikedFilter = MediaTypeFilter.Photo;
                }
                else if (string.Equals(key, "Video", StringComparison.OrdinalIgnoreCase))
                {
                    LikedFilter = MediaTypeFilter.Video;
                }
                else
                {
                    LikedFilter = MediaTypeFilter.All;
                }
            });

            SetLikedMinStarsCommand = new RelayCommand(param =>
            {
                int stars;
                if (param != null && int.TryParse(param.ToString(), out stars))
                {
                    LikedMinStars = stars;
                }
            });

            SetSavedSortCommand = new RelayCommand(param =>
            {
                string key = param as string;
                if (string.Equals(key, "SizeDesc", StringComparison.OrdinalIgnoreCase))
                {
                    SelectedSavedSort = SavedSortMode.SizeDesc;
                }
                else if (string.Equals(key, "SizeAsc", StringComparison.OrdinalIgnoreCase))
                {
                    SelectedSavedSort = SavedSortMode.SizeAsc;
                }
                else if (string.Equals(key, "RatingDesc", StringComparison.OrdinalIgnoreCase))
                {
                    SelectedSavedSort = SavedSortMode.RatingDesc;
                }
                else
                {
                    SelectedSavedSort = SavedSortMode.Newest;
                }
            });

            SetPostRatingCommand = new RelayCommand(SetPostRating);
            ChooseDownloadFolderCommand = new RelayCommand(ChooseDownloadFolder);
            OpenDownloadFolderCommand = new RelayCommand(OpenDownloadFolder);
            DeleteSavedPostPermanentlyCommand = new RelayCommand(DeleteSavedPostPermanently);
            CleanMissingSavedCommand = new RelayCommand(CleanMissingSaved);
            OpenOriginalInBrowserCommand = new RelayCommand(OpenOriginalInBrowser);
            OpenViewerCommand = new RelayCommand(OpenViewer);
            CloseViewerCommand = new RelayCommand(CloseViewer);
            PrevViewerPostCommand = new RelayCommand(() => StepViewer(-1));
            NextViewerPostCommand = new RelayCommand(() => StepViewer(1));
            PickRandomPostCommand = new RelayCommand(PickRandomPost);
            UndoToastCommand = new RelayCommand(ExecuteUndoToast);
            BlacklistViewerTagCommand = new RelayCommand(tag =>
            {
                string t = tag as string;
                if (!string.IsNullOrWhiteSpace(t))
                {
                    Settings.AddBlacklistTag(t);
                }
            });
            ToggleCinemaModeCommand = new RelayCommand(() => IsCinemaMode = !IsCinemaMode);
            ToggleViewerPhotoQualityCommand = new RelayCommand(() =>
            {
                bool nextFast = !Settings.ViewerLoadFastSample;
                Settings.ViewerLoadFastSample = nextFast;
                ShowViewerToast(nextFast ? "Качество фото: быстро (Sample)" : "Качество фото: оригинал");
            });
            SetPreviewQualityCommand = new RelayCommand(param =>
            {
                string key = param as string;
                if (string.Equals(key, "Eco", StringComparison.OrdinalIgnoreCase))
                {
                    Settings.SetPreviewQuality(PreviewQualityMode.Eco);
                    ShowGlobalToast("Превью: Эко (240px)", null);
                }
                else if (string.Equals(key, "Sharp", StringComparison.OrdinalIgnoreCase))
                {
                    Settings.SetPreviewQuality(PreviewQualityMode.Sharp);
                    ShowGlobalToast("Превью: Чётко (640px)", null);
                }
                else
                {
                    Settings.SetPreviewQuality(PreviewQualityMode.Fast);
                    ShowGlobalToast("Превью: Быстро (360px)", null);
                }
            });
            TogglePinViewerVideoCommand = new RelayCommand(TogglePinViewerVideo);
            SelectCollectionCommand = new RelayCommand(param =>
            {
                string id = param as string;
                SelectedCollectionId = string.IsNullOrWhiteSpace(id) ? string.Empty : id;
            });
            CreateCollectionCommand = new RelayCommand(CreateCollection);
            DeleteCollectionCommand = new RelayCommand(DeleteCollection);
            ToggleViewerPostInCollectionCommand = new RelayCommand(ToggleViewerPostInCollection);

            RefreshDiskFreeSpace();
            ReloadLibrary();
            ApplyDynamicTabAccent();
        }

        public void ShowGlobalToast(string message, Action undoAction)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }
            if (IsViewerOpen)
            {
                ShowViewerToast(message);
            }
            GlobalToastText = message;
            _globalToastUndoAction = undoAction;
            RaisePropertyChanged(nameof(HasToastUndo));
            _globalToastTimer.Stop();
            _globalToastTimer.Start();
        }

        private void ExecuteUndoToast()
        {
            Action undo = _globalToastUndoAction;
            _globalToastUndoAction = null;
            RaisePropertyChanged(nameof(HasToastUndo));
            GlobalToastText = string.Empty;
            _globalToastTimer.Stop();
            if (undo != null)
            {
                undo();
                ShowGlobalToast("Действие отменено", null);
            }
        }

        public void ShowViewerToast(string message)
        {
            if (!IsViewerOpen || string.IsNullOrWhiteSpace(message))
            {
                return;
            }
            ViewerToastText = message;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public double GetSavedVideoPosition(long postId)
        {
            return _storageService.GetVideoPosition(postId);
        }

        public void SaveVideoPosition(long postId, double seconds)
        {
            _storageService.SaveVideoPosition(postId, seconds);
        }

        private void SetPostRating(object parameter)
        {
            // Accepts "postId:stars" string or int (for current ViewerPost)
            PostItem target = ViewerPost;
            int stars = 0;

            string raw = parameter as string;
            if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw, out stars))
            {
                if (target == null)
                {
                    return;
                }
            }
            else if (parameter is int)
            {
                stars = (int)parameter;
                if (target == null)
                {
                    return;
                }
            }
            else
            {
                return;
            }

            int nextStars = (target.UserRating == stars) ? 0 : stars;
            target.UserRating = nextStars;
            _storageService.SetPostRating(target.Id, nextStars);

            foreach (PostItem p in Home.Posts) { if (p.Id == target.Id) p.UserRating = nextStars; }
            foreach (PostItem p in LikedPosts) { if (p.Id == target.Id) p.UserRating = nextStars; }
            foreach (PostItem p in SavedPosts) { if (p.Id == target.Id) p.UserRating = nextStars; }
            foreach (PostItem p in PinnedPosts) { if (p.Id == target.Id) p.UserRating = nextStars; }

            FilteredLikedView.Refresh();
            RefreshLibraryStats();
            if (nextStars > 0)
            {
                SoundEffectService.PlayStar(nextStars);
            }
            else
            {
                SoundEffectService.Play(UiSoundKind.Unlike);
            }
            ShowGlobalToast(nextStars > 0 ? ("Оценка " + target.DisplayId + ": " + nextStars + "★") : ("Оценка снята: " + target.DisplayId), null);
        }

        private void DeleteSavedPostPermanently(object parameter)
        {
            PostItem post = parameter as PostItem;
            if (post == null)
            {
                return;
            }

            // Immediately delete file permanently from disk (bypasses Recycle Bin completely)
            bool fileDeleted = false;
            if (!string.IsNullOrWhiteSpace(post.LocalPath) && File.Exists(post.LocalPath))
            {
                try
                {
                    File.SetAttributes(post.LocalPath, FileAttributes.Normal);
                    File.Delete(post.LocalPath);
                    fileDeleted = true;
                }
                catch (Exception ex)
                {
                    ShowGlobalToast("Не удалось удалить файл: " + ex.Message, null);
                    return;
                }
            }

            _storageService.DeleteDownloadedPost(post.Id);

            if (ViewerPost != null && ViewerPost.Id == post.Id)
            {
                CloseViewer();
            }

            SavedPosts.Remove(post);
            foreach (PostItem p in Home.Posts)
            {
                if (p.Id == post.Id)
                {
                    p.IsDownloaded = false;
                    p.LocalPath = string.Empty;
                    p.StatusText = p.IsLiked ? "В избранном" : "Готово";
                }
            }
            foreach (PostItem p in LikedPosts)
            {
                if (p.Id == post.Id)
                {
                    p.IsDownloaded = false;
                    p.LocalPath = string.Empty;
                    p.StatusText = "В избранном";
                }
            }

            _settings.TotalDeletesCount++;
            _settingsService.Save(_settings);

            RaisePropertyChanged(nameof(SavedCount));
            FilteredSavedView.Refresh();
            RefreshDiskFreeSpace();
            RefreshLibraryStats();
            SoundEffectService.Play(UiSoundKind.Delete);
            ShowGlobalToast(fileDeleted ? ("Удалено навсегда: " + post.DisplayId) : ("Запись удалена: " + post.DisplayId), null);
        }

        private void CleanMissingSaved()
        {
            int removed = _storageService.DeleteMissingDownloadedPosts();
            if (removed > 0)
            {
                ReloadLibrary();
                ShowGlobalToast("Очищено пустых записей: " + removed, null);
            }
            else
            {
                ShowGlobalToast("Все файлы на месте — пустых записей нет.", null);
            }
        }

        private void OpenDownloadFolder()
        {
            string folder = DownloadFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                ShowGlobalToast("Сначала выберите папку сохранения в «Скачанных».", null);
                return;
            }
            if (!Directory.Exists(folder))
            {
                try
                {
                    Directory.CreateDirectory(folder);
                }
                catch (Exception ex)
                {
                    ShowGlobalToast("Не удалось открыть папку: " + ex.Message, null);
                    return;
                }
            }
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowGlobalToast("Ошибка открытия папки: " + ex.Message, null);
            }
        }

        private void OpenOriginalInBrowser(object parameter)
        {
            PostItem post = (parameter as PostItem) ?? ViewerPost;
            if (post == null || post.Id <= 0)
            {
                return;
            }
            string url = "https://rule34.xxx/index.php?page=post&s=view&id=" + post.Id;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                ShowGlobalToast("Открыт оригинал " + post.DisplayId, null);
            }
            catch (Exception ex)
            {
                ShowGlobalToast("Не удалось открыть ссылку: " + ex.Message, null);
            }
        }

        public void PickRandomPost()
        {
            IList<PostItem> list = GetActiveFeedList();
            if (list == null || list.Count == 0)
            {
                ShowGlobalToast("Лента пуста — нечего крутить.", null);
                return;
            }
            int nextIndex = _rng.Next(list.Count);
            if (list.Count > 1 && ViewerPost != null && list[nextIndex].Id == ViewerPost.Id)
            {
                nextIndex = (nextIndex + 1) % list.Count;
            }
            SoundEffectService.Play(UiSoundKind.Random);
            OpenViewer(list[nextIndex]);
            ShowViewerToast("Случайный пост: " + list[nextIndex].DisplayId);
        }

        private void ApplySavedSort()
        {
            List<PostItem> sorted;
            switch (_savedSortMode)
            {
                case SavedSortMode.SizeDesc:
                    sorted = SavedPosts.OrderByDescending(p => p.FileSizeBytes).ToList();
                    break;
                case SavedSortMode.SizeAsc:
                    sorted = SavedPosts.OrderBy(p => p.FileSizeBytes).ToList();
                    break;
                case SavedSortMode.RatingDesc:
                    sorted = SavedPosts.OrderByDescending(p => p.UserRating).ThenByDescending(p => p.Score).ToList();
                    break;
                case SavedSortMode.Newest:
                default:
                    sorted = _storageService.GetDownloadedPosts();
                    break;
            }
            if (_savedSortMode == SavedSortMode.Newest)
            {
                ReloadLibrary();
                return;
            }
            SavedPosts.Clear();
            foreach (PostItem p in sorted)
            {
                SavedPosts.Add(p);
            }
            FilteredSavedView.Refresh();
        }

        private void RefreshDiskFreeSpace()
        {
            DiskFreeSpaceText = MediaCacheService.GetDiskFreeSpaceText(_downloadFolder);
        }

        private void RefreshLibraryStats()
        {
            LibraryStatsText = _storageService.BuildLibraryStatsSummary();
            CheckAchievements();
        }

        private void ApplyDynamicTabAccent()
        {
            if (!_settings.EnableDynamicTabAccent)
            {
                ThemeService.ApplyTabAccent(null);
                return;
            }
            switch (_activeTab)
            {
                case AppTab.TabLiked:
                    ThemeService.ApplyTabAccent("#E11D48");
                    break;
                case AppTab.TabSaved:
                    ThemeService.ApplyTabAccent("#22C55E");
                    break;
                case AppTab.TabPinned:
                    ThemeService.ApplyTabAccent("#F59E0B");
                    break;
                default:
                    ThemeService.ApplyTabAccent(null);
                    break;
            }
        }

        private void UpdateAmbilightForViewerPost()
        {
            if (_viewerPost == null || !_settings.EnableAmbilight)
            {
                AmbilightBrush = CreateAmbilightBrush(Color.FromRgb(40, 40, 52));
                return;
            }
            string src = !string.IsNullOrWhiteSpace(_viewerPost.LocalPath) && File.Exists(_viewerPost.LocalPath) && !_viewerPost.IsVideo
                ? _viewerPost.LocalPath
                : _viewerPost.PreviewUrl;
            Task.Run(() =>
            {
                Color c = MediaCacheService.ExtractDominantColor(src);
                Application app = Application.Current;
                if (app != null)
                {
                    app.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        AmbilightBrush = CreateAmbilightBrush(c);
                    }));
                }
            });
        }

        private static Brush CreateAmbilightBrush(Color color)
        {
            RadialGradientBrush brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.5, 0.5),
                Center = new Point(0.5, 0.5),
                RadiusX = 0.65,
                RadiusY = 0.65
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(110, color.R, color.G, color.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(40, color.R, color.G, color.B), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0));
            brush.Freeze();
            return brush;
        }

        private ObservableCollection<AchievementItem> BuildAchievementsList()
        {
            HashSet<string> unlocked = new HashSet<string>(_settings.UnlockedAchievements ?? new ObservableCollection<string>());
            return new ObservableCollection<AchievementItem>
            {
                new AchievementItem("likes_10", "Первый вкус", "Добавить 10 постов в избранное", "♥", unlocked.Contains("likes_10")),
                new AchievementItem("saved_10", "Коллекционер", "Скачать 10 файлов на диск", "★", unlocked.Contains("saved_10")),
                new AchievementItem("views_50", "Зритель", "Просмотреть 50 постов", "◉", unlocked.Contains("views_50")),
                new AchievementItem("night_owl", "Ночной зритель", "Открыть 10 постов после 23:00", "☾", unlocked.Contains("night_owl")),
                new AchievementItem("cleaner", "Чистюля", "Удалить файл навсегда из «Скачанных»", "✕", unlocked.Contains("cleaner"))
            };
        }

        private void CheckAchievements()
        {
            TryUnlock("likes_10", LikedPosts.Count >= 10);
            TryUnlock("saved_10", SavedPosts.Count >= 10);
            TryUnlock("views_50", _settings.TotalViewsCount >= 50);
            TryUnlock("night_owl", _settings.NightViewsCount >= 10);
            TryUnlock("cleaner", _settings.TotalDeletesCount >= 1);
        }

        private void TryUnlock(string id, bool condition)
        {
            if (!condition)
            {
                return;
            }
            AchievementItem item = Achievements.FirstOrDefault(a => a.Id == id);
            if (item == null || item.IsUnlocked)
            {
                return;
            }
            item.IsUnlocked = true;
            if (_settings.UnlockedAchievements == null)
            {
                _settings.UnlockedAchievements = new ObservableCollection<string>();
            }
            if (!_settings.UnlockedAchievements.Contains(id))
            {
                _settings.UnlockedAchievements.Add(id);
                _settingsService.Save(_settings);
            }
            AchievementToastTitle = "Достижение разблокировано: " + item.Title;
            AchievementToastDesc = item.Description;
            AchievementToastVisible = true;
            SoundEffectService.Play(UiSoundKind.Achievement);
            _achievementTimer.Stop();
            _achievementTimer.Start();
        }

        private IList<PostItem> GetActiveFeedList()
        {
            if (_activeTab == AppTab.TabLiked)
            {
                return FilteredLikedView.Cast<PostItem>().ToList();
            }
            if (_activeTab == AppTab.TabSaved)
            {
                return FilteredSavedView.Cast<PostItem>().ToList();
            }
            if (_activeTab == AppTab.TabPinned)
            {
                return FilteredPinnedView.Cast<PostItem>().ToList();
            }
            return Home.Posts;
        }

        private void MarkPostViewed(PostItem post)
        {
            if (post == null)
            {
                return;
            }
            if (!post.IsViewed)
            {
                post.IsViewed = true;
            }
            _storageService.MarkViewed(post.Id);
            _settings.TotalViewsCount++;
            int hour = DateTime.Now.Hour;
            if (hour >= 23 || hour < 6)
            {
                _settings.NightViewsCount++;
            }
            _settingsService.Save(_settings);

            foreach (PostItem p in Home.Posts)
            {
                if (p.Id == post.Id && !p.IsViewed)
                {
                    p.IsViewed = true;
                }
            }
            foreach (PostItem p in LikedPosts)
            {
                if (p.Id == post.Id && !p.IsViewed)
                {
                    p.IsViewed = true;
                }
            }
            foreach (PostItem p in SavedPosts)
            {
                if (p.Id == post.Id && !p.IsViewed)
                {
                    p.IsViewed = true;
                }
            }
            foreach (PostItem p in PinnedPosts)
            {
                if (p.Id == post.Id && !p.IsViewed)
                {
                    p.IsViewed = true;
                }
            }
            CheckAchievements();
        }

        public void OpenViewer(object parameter)
        {
            PostItem post = parameter as PostItem;
            if (post == null)
            {
                return;
            }
            IList<PostItem> list = GetActiveFeedList();
            _viewerIndex = list != null ? list.IndexOf(post) : -1;
            MarkPostViewed(post);
            ViewerPost = post;
            Home.SelectedPost = post;
            if (_activeTab == AppTab.TabHome)
            {
                Home.JumpToPostPage(post);
            }
            Home.PrefetchAdjacentPosts(post, list);
            RaisePropertyChanged(nameof(ViewerCounterText));
        }

        public void CloseViewer()
        {
            _toastTimer.Stop();
            ViewerToastText = string.Empty;
            IsCinemaMode = false;
            BottomProgressPercent = 0.0;
            _viewerIndex = -1;
            ViewerPost = null;
        }

        public void StepViewer(int delta)
        {
            IList<PostItem> list = GetActiveFeedList();
            if (list == null || list.Count == 0 || _viewerPost == null)
            {
                return;
            }
            int idx = _viewerIndex;
            if (idx < 0 || idx >= list.Count)
            {
                idx = list.IndexOf(_viewerPost);
            }
            if (idx < 0)
            {
                idx = 0;
            }
            int nextIndex = (idx + delta + list.Count) % list.Count;
            _viewerIndex = nextIndex;
            PostItem nextPost = list[nextIndex];
            MarkPostViewed(nextPost);
            ViewerPost = nextPost;
            Home.SelectedPost = nextPost;
            if (_activeTab == AppTab.TabHome)
            {
                Home.JumpToPostPage(nextPost);
            }
            Home.PrefetchAdjacentPosts(nextPost, list);
            RaisePropertyChanged(nameof(ViewerCounterText));
        }

        public void NavigateTo(AppTab tab)
        {
            ActiveTab = tab;
        }

        private void ReloadLibrary()
        {
            HashSet<long> viewedIds = _storageService.GetViewedIds();
            Dictionary<long, int> ratings = _storageService.GetAllPostRatings();
            Dictionary<long, string> pinnedDates = _storageService.GetPinnedDates();
            HashSet<long> likedIds = new HashSet<long>();
            HashSet<long> savedIds = new HashSet<long>();

            LikedPosts.Clear();
            foreach (PostItem item in _storageService.GetLikedPosts())
            {
                likedIds.Add(item.Id);
                item.IsViewed = viewedIds.Contains(item.Id);
                string pinUtc;
                if (pinnedDates.TryGetValue(item.Id, out pinUtc))
                {
                    item.IsPinned = true;
                    item.PinnedUtc = pinUtc;
                }
                int s;
                if (ratings.TryGetValue(item.Id, out s))
                {
                    item.UserRating = s;
                }
                item.RebuildMetaChips(_settings.CardFields);
                Home.SyncPostCacheState(item);
                LikedPosts.Add(item);
            }

            SavedPosts.Clear();
            foreach (PostItem item in _storageService.GetDownloadedPosts())
            {
                savedIds.Add(item.Id);
                item.IsViewed = viewedIds.Contains(item.Id);
                string pinUtc;
                if (pinnedDates.TryGetValue(item.Id, out pinUtc))
                {
                    item.IsPinned = true;
                    item.PinnedUtc = pinUtc;
                }
                int s;
                if (ratings.TryGetValue(item.Id, out s))
                {
                    item.UserRating = s;
                }
                item.RebuildMetaChips(_settings.CardFields);
                Home.SyncPostCacheState(item);
                SavedPosts.Add(item);
            }

            PinnedPosts.Clear();
            foreach (PostItem item in _storageService.GetPinnedPosts())
            {
                item.IsLiked = likedIds.Contains(item.Id);
                item.IsDownloaded = savedIds.Contains(item.Id);
                item.IsViewed = viewedIds.Contains(item.Id);
                int s;
                if (ratings.TryGetValue(item.Id, out s))
                {
                    item.UserRating = s;
                }
                item.RebuildMetaChips(_settings.CardFields);
                Home.SyncPostCacheState(item);
                PinnedPosts.Add(item);
            }

            foreach (PostItem p in Home.Posts)
            {
                string pinUtc;
                bool isPinned = pinnedDates.TryGetValue(p.Id, out pinUtc);
                p.IsPinned = isPinned;
                p.PinnedUtc = isPinned ? pinUtc : string.Empty;
            }

            RaisePropertyChanged(nameof(LikedCount));
            RaisePropertyChanged(nameof(SavedCount));
            RaisePropertyChanged(nameof(PinnedCount));
            RaisePropertyChanged(nameof(HasPinnedPosts));
            RaisePropertyChanged(nameof(IsPinnedEmpty));
            FilteredLikedView.Refresh();
            FilteredSavedView.Refresh();
            FilteredPinnedView.Refresh();
            RefreshDiskFreeSpace();
            RefreshLibraryStats();
        }

        private void RebuildAllMetaChips()
        {
            Home.RebuildAllMetaChips();
            foreach (PostItem item in LikedPosts)
            {
                item.RebuildMetaChips(_settings.CardFields);
            }
            foreach (PostItem item in SavedPosts)
            {
                item.RebuildMetaChips(_settings.CardFields);
            }
            foreach (PostItem item in PinnedPosts)
            {
                item.RebuildMetaChips(_settings.CardFields);
            }
        }

        private void OnAppearanceChanged()
        {
            ApplyDynamicTabAccent();
            RaisePropertyChanged(nameof(Settings));
        }

        private bool FilterLikedPost(object obj)
        {
            PostItem post = obj as PostItem;
            if (post == null)
            {
                return false;
            }

            if (LikedFilter == MediaTypeFilter.Photo && post.IsVideo)
            {
                return false;
            }
            if (LikedFilter == MediaTypeFilter.Video && !post.IsVideo)
            {
                return false;
            }
            if (_likedMinStars > 0 && post.UserRating < _likedMinStars)
            {
                return false;
            }
            if (!string.IsNullOrEmpty(_selectedCollectionId))
            {
                MediaCollection col = Collections.FirstOrDefault(c => string.Equals(c.Id, _selectedCollectionId, StringComparison.OrdinalIgnoreCase));
                if (col == null || col.PostIds == null || !col.PostIds.Contains(post.Id))
                {
                    return false;
                }
            }

            string q = (LikedSearch ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(q))
            {
                return true;
            }

            return MatchesQuery(post, q);
        }

        private void TogglePinViewerVideo()
        {
            if (_viewerPost == null || !_viewerPost.IsVideo)
            {
                return;
            }
            string url = _viewerPost.ResolveVideoUrl(MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality));
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            if (_settings.PinnedVideoUrls == null)
            {
                _settings.PinnedVideoUrls = new ObservableCollection<string>();
            }
            int existingIdx = -1;
            for (int i = 0; i < _settings.PinnedVideoUrls.Count; i++)
            {
                if (string.Equals(_settings.PinnedVideoUrls[i], url, StringComparison.OrdinalIgnoreCase))
                {
                    existingIdx = i;
                    break;
                }
            }
            bool pinned;
            if (existingIdx >= 0)
            {
                _settings.PinnedVideoUrls.RemoveAt(existingIdx);
                pinned = false;
            }
            else
            {
                _settings.PinnedVideoUrls.Add(url);
                pinned = true;
            }
            MediaCacheService.SetPinnedVideoUrls(_settings.PinnedVideoUrls);
            _settingsService.Save(_settings);
            _viewerPost.IsPinnedInCache = pinned;
            SyncPostPinnedState(url, pinned);
            Settings.RefreshCacheStats();
            RaisePropertyChanged(nameof(IsViewerVideoPinned));
            RaisePropertyChanged(nameof(ViewerPinLabel));
            RaisePropertyChanged(nameof(ViewerPinTooltip));
            ShowViewerToast(pinned ? "Видео закреплено в кэше" : "Закрепление снято");
        }

        private void CreateCollection(object parameter)
        {
            string raw = (parameter as string) ?? NewCollectionName;
            string name = (raw ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name))
            {
                ShowGlobalToast("Введите название коллекции", null);
                return;
            }
            bool exists = Collections.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (exists)
            {
                ShowGlobalToast("Такая коллекция уже существует", null);
                return;
            }
            MediaCollection col = new MediaCollection(name);
            if (_viewerPost != null)
            {
                if (!_viewerPost.IsLiked)
                {
                    Home.ToggleLikeCommand.Execute(_viewerPost);
                }
                col.PostIds.Add(_viewerPost.Id);
                col.NotifyCountChanged();
            }
            Collections.Add(col);
            _settings.Collections = Collections;
            _settingsService.Save(_settings);
            NewCollectionName = string.Empty;
            RaisePropertyChanged(nameof(HasCollections));
            RefreshViewerCollectionItems();
            FilteredLikedView.Refresh();
            ShowGlobalToast("Коллекция «" + name + "» создана", null);
        }

        private void DeleteCollection(object parameter)
        {
            MediaCollection col = parameter as MediaCollection;
            if (col == null)
            {
                return;
            }
            if (Collections.Remove(col))
            {
                if (string.Equals(_selectedCollectionId, col.Id, StringComparison.OrdinalIgnoreCase))
                {
                    SelectedCollectionId = string.Empty;
                }
                _settings.Collections = Collections;
                _settingsService.Save(_settings);
                RaisePropertyChanged(nameof(HasCollections));
                RefreshViewerCollectionItems();
                FilteredLikedView.Refresh();
                ShowGlobalToast("Коллекция удалена: " + col.Name, null);
            }
        }

        private void ToggleViewerPostInCollection(object parameter)
        {
            if (_viewerPost == null)
            {
                return;
            }
            string colId = parameter as string;
            if (parameter is CollectionMembershipItem)
            {
                colId = ((CollectionMembershipItem)parameter).Id;
            }
            if (string.IsNullOrWhiteSpace(colId))
            {
                return;
            }
            MediaCollection col = Collections.FirstOrDefault(c => string.Equals(c.Id, colId, StringComparison.OrdinalIgnoreCase));
            if (col == null)
            {
                return;
            }
            if (col.PostIds == null)
            {
                col.PostIds = new ObservableCollection<long>();
            }
            bool added;
            if (col.PostIds.Contains(_viewerPost.Id))
            {
                col.PostIds.Remove(_viewerPost.Id);
                added = false;
            }
            else
            {
                if (!_viewerPost.IsLiked)
                {
                    Home.ToggleLikeCommand.Execute(_viewerPost);
                }
                col.PostIds.Add(_viewerPost.Id);
                added = true;
            }
            col.NotifyCountChanged();
            _settings.Collections = Collections;
            _settingsService.Save(_settings);
            RefreshViewerCollectionItems();
            FilteredLikedView.Refresh();
            ShowViewerToast(added ? ("Добавлено в «" + col.Name + "»") : ("Убрано из «" + col.Name + "»"));
        }

        public void RefreshViewerCollectionItems()
        {
            ViewerCollectionItems.Clear();
            if (Collections == null)
            {
                return;
            }
            long currentId = _viewerPost != null ? _viewerPost.Id : 0L;
            for (int i = 0; i < Collections.Count; i++)
            {
                MediaCollection col = Collections[i];
                bool member = currentId > 0L && col.PostIds != null && col.PostIds.Contains(currentId);
                ViewerCollectionItems.Add(new CollectionMembershipItem
                {
                    Id = col.Id,
                    Name = col.Name,
                    ItemCount = col.ItemCount,
                    IsMember = member
                });
            }
        }

        private void ApplyVideoCacheProgress(string url, double percent, bool isCompleted)
        {
            UpdateCollectionVideoProgress(Home.Posts, url, percent, isCompleted);
            UpdateCollectionVideoProgress(LikedPosts, url, percent, isCompleted);
            UpdateCollectionVideoProgress(SavedPosts, url, percent, isCompleted);
            UpdateCollectionVideoProgress(PinnedPosts, url, percent, isCompleted);
            if (isCompleted)
            {
                Settings.RefreshCacheStats();
            }
        }

        private void UpdateCollectionVideoProgress(IEnumerable<PostItem> items, string url, double percent, bool isCompleted)
        {
            if (items == null)
            {
                return;
            }
            VideoStreamQuality eff = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
            foreach (PostItem p in items)
            {
                if (p == null || !p.IsVideo)
                {
                    continue;
                }
                string resolved = p.ResolveVideoUrl(eff);
                if (string.Equals(resolved, url, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.FileUrl, url, StringComparison.OrdinalIgnoreCase))
                {
                    if (isCompleted)
                    {
                        p.IsVideoCached = true;
                        p.IsVideoBuffering = false;
                        p.CacheProgressPercent = 100.0;
                    }
                    else
                    {
                        p.IsVideoBuffering = true;
                        p.CacheProgressPercent = percent;
                    }
                }
            }
        }

        private void ApplyVideoSizeDiscovered(string url, long totalBytes)
        {
            UpdateCollectionVideoSize(Home.Posts, url, totalBytes);
            UpdateCollectionVideoSize(LikedPosts, url, totalBytes);
            UpdateCollectionVideoSize(SavedPosts, url, totalBytes);
            UpdateCollectionVideoSize(PinnedPosts, url, totalBytes);
        }

        private void UpdateCollectionVideoSize(IEnumerable<PostItem> items, string url, long totalBytes)
        {
            if (items == null)
            {
                return;
            }
            VideoStreamQuality eff = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
            foreach (PostItem p in items)
            {
                if (p == null || !p.IsVideo || p.FileSizeBytes == totalBytes)
                {
                    continue;
                }
                string resolved = p.ResolveVideoUrl(eff);
                if (string.Equals(resolved, url, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.FileUrl, url, StringComparison.OrdinalIgnoreCase))
                {
                    p.FileSizeBytes = totalBytes;
                    p.RebuildMetaChips(_settings.CardFields);
                }
            }
        }

        private void SyncPostPinnedState(string url, bool pinned)
        {
            UpdateCollectionPinState(Home.Posts, url, pinned);
            UpdateCollectionPinState(LikedPosts, url, pinned);
            UpdateCollectionPinState(SavedPosts, url, pinned);
            UpdateCollectionPinState(PinnedPosts, url, pinned);
        }

        private void UpdateCollectionPinState(IEnumerable<PostItem> items, string url, bool pinned)
        {
            if (items == null)
            {
                return;
            }
            VideoStreamQuality eff = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
            foreach (PostItem p in items)
            {
                if (p == null || !p.IsVideo)
                {
                    continue;
                }
                string resolved = p.ResolveVideoUrl(eff);
                if (string.Equals(resolved, url, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.FileUrl, url, StringComparison.OrdinalIgnoreCase))
                {
                    p.IsPinnedInCache = pinned;
                }
            }
        }

        private void SyncCollectionPostsCacheState()
        {
            foreach (PostItem p in LikedPosts)
            {
                Home.SyncPostCacheState(p);
            }
            foreach (PostItem p in SavedPosts)
            {
                Home.SyncPostCacheState(p);
            }
            foreach (PostItem p in PinnedPosts)
            {
                Home.SyncPostCacheState(p);
            }
        }

        private bool FilterPinnedPost(object obj)
        {
            PostItem post = obj as PostItem;
            if (post == null)
            {
                return false;
            }
            string q = (PinnedSearch ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(q))
            {
                return true;
            }
            return MatchesQuery(post, q);
        }

        private bool FilterSavedPost(object obj)
        {
            PostItem post = obj as PostItem;
            if (post == null)
            {
                return false;
            }
            string q = (SavedSearch ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(q))
            {
                post.MatchHint = string.Empty;
                return true;
            }
            if (post.Id.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                post.MatchHint = "ID: " + post.DisplayId;
                return true;
            }
            if (!string.IsNullOrEmpty(post.Owner) && post.Owner.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                post.MatchHint = "Автор: " + post.Owner;
                return true;
            }
            if (!string.IsNullOrEmpty(post.Tags) && post.Tags.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string hit = post.TagList.FirstOrDefault(t => t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                post.MatchHint = "Тег: " + (hit ?? q);
                return true;
            }
            if (!string.IsNullOrEmpty(post.LocalPath) && post.LocalPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                post.MatchHint = "Файл: " + Path.GetFileName(post.LocalPath);
                return true;
            }
            post.MatchHint = string.Empty;
            return false;
        }

        private static bool MatchesQuery(PostItem post, string query)
        {
            return post.Id.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (!string.IsNullOrEmpty(post.Tags) && post.Tags.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (!string.IsNullOrEmpty(post.Owner) && post.Owner.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void ChooseDownloadFolder()
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Выберите папку для скачанных файлов",
                ValidateNames = false,
                CheckFileExists = false,
                CheckPathExists = true,
                FileName = "Выбор папки"
            };

            if (!string.IsNullOrWhiteSpace(DownloadFolder) && Directory.Exists(DownloadFolder))
            {
                dialog.InitialDirectory = DownloadFolder;
            }

            if (dialog.ShowDialog() == true)
            {
                string selectedDir = Path.GetDirectoryName(dialog.FileName);
                if (!string.IsNullOrWhiteSpace(selectedDir))
                {
                    DownloadFolder = selectedDir;
                }
            }
        }
    }
}
