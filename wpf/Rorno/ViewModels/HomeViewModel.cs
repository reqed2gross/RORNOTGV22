using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.ViewModels
{
    public class FeedTagChip : ObservableObject
    {
        private bool _isSelected;

        public string Tag { get; set; }
        public int Count { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }
    }

    public class HomeViewModel : ObservableObject
    {
        private const int FeedPageSize = 30;
        private const int MaxSearchHistoryItems = 12;

        private readonly Rule34Client _apiClient;
        private readonly SqliteStorageService _storageService;
        private readonly JsonSettingsService _settingsService;
        private readonly AppSettings _settings;
        private readonly Action _onLibraryChanged;
        private readonly Dictionary<string, int> _nextPageByQuery =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private CancellationTokenSource _cts;
        private string _apiUserId;
        private string _apiKey;
        private string _tags;
        private int _limit;
        private int _pages;
        private SortMode _selectedSortMode;
        private MediaCategory _selectedMediaCategory;
        private bool _isLoading;
        private double _progressValue;
        private string _statusMessage;
        private string _credentialsNotice;
        private bool _isSuggestionsOpen;
        private int _currentFeedPage = 1;
        private PostItem _selectedPost;
        private OrientationFilter _orientationFilter;
        private ResolutionFilter _resolutionFilter;
        private MaxPostSizeFilter _maxSizeFilter;
        private bool _showCachedOnly;
        private List<long> _lastClearedHistoryIds;
        private string _lastApiTags = string.Empty;
        private bool _lastHitEnd;
        private string _lastQuerySignature;
        private int _lastRequestedLimit;
        private bool _isAppendingPage;
        private bool _isAdvancedFiltersExpanded;
        private int _lastFilteredCount;
        private readonly List<string> _activeFeedTagFilters = new List<string>();

        public ObservableCollection<PostItem> Posts { get; private set; }
        public ObservableCollection<PostItem> DisplayedPosts { get; private set; }
        public ObservableCollection<FeedTagChip> FeedTagChips { get; private set; }
        public ObservableCollection<string> SearchHistory { get; private set; }
        public ObservableCollection<string> RecentSuggestions { get; private set; }
        public ObservableCollection<string> SearchSuggestions { get; private set; }
        public ObservableCollection<string> QuickSuggestions { get; private set; }
        public ObservableCollection<SearchPreset> SearchPresets { get; private set; }

        public string ApiUserId
        {
            get { return _apiUserId; }
            set { SetProperty(ref _apiUserId, value); }
        }

        public string ApiKey
        {
            get { return _apiKey; }
            set { SetProperty(ref _apiKey, value); }
        }

        public string Tags
        {
            get { return _tags; }
            set
            {
                if (SetProperty(ref _tags, value))
                {
                    RefreshSuggestions();
                }
            }
        }

        public int Limit
        {
            get { return _limit; }
            set { SetProperty(ref _limit, Math.Max(1, Math.Min(100, value))); }
        }

        public int Pages
        {
            get { return _pages; }
            set { SetProperty(ref _pages, Math.Max(1, Math.Min(20, value))); }
        }

        public SortMode SelectedSortMode
        {
            get { return _selectedSortMode; }
            set
            {
                if (SetProperty(ref _selectedSortMode, value))
                {
                    _settings.DefaultSortMode = value;
                    _settingsService.Save(_settings);
                    RaisePropertyChanged(nameof(IsSortNewest));
                    RaisePropertyChanged(nameof(IsSortPopular));
                    RaisePropertyChanged(nameof(IsSortMostLiked));
                    RaisePropertyChanged(nameof(IsSortMostViewed));
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                }
            }
        }

        public bool IsSortNewest { get { return _selectedSortMode == SortMode.Newest; } }
        public bool IsSortPopular { get { return _selectedSortMode == SortMode.Popular; } }
        public bool IsSortMostLiked { get { return _selectedSortMode == SortMode.MostLiked; } }
        public bool IsSortMostViewed { get { return _selectedSortMode == SortMode.MostViewed; } }

        public MediaCategory SelectedMediaCategory
        {
            get { return _selectedMediaCategory; }
            set
            {
                if (SetProperty(ref _selectedMediaCategory, value))
                {
                    _settings.DefaultMediaCategory = value;
                    _settingsService.Save(_settings);
                    RaisePropertyChanged(nameof(IsCategoryAll));
                    RaisePropertyChanged(nameof(IsCategoryPhoto));
                    RaisePropertyChanged(nameof(IsCategoryVideo));
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                }
            }
        }

        public bool IsCategoryAll { get { return _selectedMediaCategory == MediaCategory.All; } }
        public bool IsCategoryPhoto { get { return _selectedMediaCategory == MediaCategory.Photo; } }
        public bool IsCategoryVideo { get { return _selectedMediaCategory == MediaCategory.Video; } }

        public OrientationFilter SelectedOrientation
        {
            get { return _orientationFilter; }
            set
            {
                if (SetProperty(ref _orientationFilter, value))
                {
                    RaisePropertyChanged(nameof(IsOrientAll));
                    RaisePropertyChanged(nameof(IsOrientLandscape));
                    RaisePropertyChanged(nameof(IsOrientPortrait));
                    RaisePropertyChanged(nameof(IsOrientSquare));
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                    GoToFeedPage(1);
                }
            }
        }

        public bool IsOrientAll { get { return _orientationFilter == OrientationFilter.All; } }
        public bool IsOrientLandscape { get { return _orientationFilter == OrientationFilter.Landscape; } }
        public bool IsOrientPortrait { get { return _orientationFilter == OrientationFilter.Portrait; } }
        public bool IsOrientSquare { get { return _orientationFilter == OrientationFilter.Square; } }

        public ResolutionFilter SelectedResolution
        {
            get { return _resolutionFilter; }
            set
            {
                if (SetProperty(ref _resolutionFilter, value))
                {
                    RaisePropertyChanged(nameof(IsResAll));
                    RaisePropertyChanged(nameof(IsResHd));
                    RaisePropertyChanged(nameof(IsRes4K));
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                    GoToFeedPage(1);
                }
            }
        }

        public bool IsResAll { get { return _resolutionFilter == ResolutionFilter.All; } }
        public bool IsResHd { get { return _resolutionFilter == ResolutionFilter.HdPlus; } }
        public bool IsRes4K { get { return _resolutionFilter == ResolutionFilter.Uhd4K; } }

        public MaxPostSizeFilter SelectedMaxSizeFilter
        {
            get { return _maxSizeFilter; }
            set
            {
                if (SetProperty(ref _maxSizeFilter, value))
                {
                    RaisePropertyChanged(nameof(IsSizeAll));
                    RaisePropertyChanged(nameof(IsSize5));
                    RaisePropertyChanged(nameof(IsSize15));
                    RaisePropertyChanged(nameof(IsSize30));
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                    GoToFeedPage(1);
                }
            }
        }

        public bool IsSizeAll { get { return _maxSizeFilter == MaxPostSizeFilter.All; } }
        public bool IsSize5 { get { return _maxSizeFilter == MaxPostSizeFilter.Under5Mb; } }
        public bool IsSize15 { get { return _maxSizeFilter == MaxPostSizeFilter.Under15Mb; } }
        public bool IsSize30 { get { return _maxSizeFilter == MaxPostSizeFilter.Under30Mb; } }

        public bool ShowCachedOnly
        {
            get { return _showCachedOnly; }
            set
            {
                if (SetProperty(ref _showCachedOnly, value))
                {
                    RaisePropertyChanged(nameof(HasActiveAdvancedFilters));
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                    GoToFeedPage(1);
                }
            }
        }

        public bool IsAdvancedFiltersExpanded
        {
            get { return _isAdvancedFiltersExpanded; }
            set
            {
                if (SetProperty(ref _isAdvancedFiltersExpanded, value))
                {
                    RaisePropertyChanged(nameof(AdvancedFiltersButtonText));
                }
            }
        }

        private int ActiveAdvancedFiltersCount
        {
            get
            {
                int count = 0;
                if (_selectedSortMode != SortMode.Newest) count++;
                if (_selectedMediaCategory != MediaCategory.All) count++;
                if (_orientationFilter != OrientationFilter.All) count++;
                if (_resolutionFilter != ResolutionFilter.All) count++;
                if (_maxSizeFilter != MaxPostSizeFilter.All) count++;
                if (_showCachedOnly) count++;
                return count;
            }
        }

        public bool HasActiveAdvancedFilters
        {
            get { return ActiveAdvancedFiltersCount > 0; }
        }

        public string AdvancedFiltersButtonText
        {
            get
            {
                int count = ActiveAdvancedFiltersCount;
                string arrow = _isAdvancedFiltersExpanded ? "▴" : "▾";
                return count > 0
                    ? "Дополнительно · " + count + " " + arrow
                    : "Дополнительно " + arrow;
            }
        }

        public bool HasFeedTagChips
        {
            get { return FeedTagChips != null && FeedTagChips.Count > 0; }
        }

        public bool HasActiveFeedTagFilters
        {
            get { return _activeFeedTagFilters.Count > 0; }
        }

        public string ActiveFeedTagFilterSummary
        {
            get
            {
                if (_activeFeedTagFilters.Count == 0)
                {
                    return string.Empty;
                }
                return "Теги: " + string.Join(" + ", _activeFeedTagFilters) + " (" + _lastFilteredCount + " из " + Posts.Count + ")";
            }
        }

        public bool IsSuggestionsOpen
        {
            get { return _isSuggestionsOpen; }
            set { SetProperty(ref _isSuggestionsOpen, value); }
        }

        public bool HasSearchHistory
        {
            get { return SearchHistory.Count > 0; }
        }

        public bool HasRecentSuggestions
        {
            get { return RecentSuggestions.Count > 0; }
        }

        public bool HasTagSuggestions
        {
            get { return SearchSuggestions.Count > 0; }
        }

        public bool HasAnySuggestions
        {
            get { return HasRecentSuggestions || HasTagSuggestions; }
        }

        public bool ShowSuggestionsDivider
        {
            get { return HasRecentSuggestions && HasTagSuggestions; }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            private set
            {
                if (SetProperty(ref _isLoading, value))
                {
                    RaisePropertyChanged(nameof(CanStart));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool CanStart
        {
            get { return !_isLoading; }
        }

        public double ProgressValue
        {
            get { return _progressValue; }
            set { SetProperty(ref _progressValue, Math.Max(0.0, Math.Min(100.0, value))); }
        }

        public string StatusMessage
        {
            get { return _statusMessage; }
            set { SetProperty(ref _statusMessage, value); }
        }

        public string CredentialsNotice
        {
            get { return _credentialsNotice; }
            set { SetProperty(ref _credentialsNotice, value); }
        }

        public int CurrentFeedPage
        {
            get { return _currentFeedPage; }
            private set
            {
                if (SetProperty(ref _currentFeedPage, value))
                {
                    RaisePropertyChanged(nameof(FeedPageInfo));
                    RaisePropertyChanged(nameof(CanPrevFeedPage));
                    RaisePropertyChanged(nameof(CanNextFeedPage));
                }
            }
        }

        public int TotalFeedPages
        {
            get
            {
                if (_lastFilteredCount == 0)
                {
                    return 1;
                }
                return (int)Math.Ceiling(_lastFilteredCount / (double)FeedPageSize);
            }
        }

        public bool HasMultipleFeedPages
        {
            get { return _lastFilteredCount > FeedPageSize; }
        }

        public bool CanPrevFeedPage
        {
            get { return _currentFeedPage > 1; }
        }

        public bool CanNextFeedPage
        {
            get { return _currentFeedPage < TotalFeedPages; }
        }

        public string FeedPageInfo
        {
            get
            {
                if (_lastFilteredCount != Posts.Count && Posts.Count > 0)
                {
                    return "Стр. " + _currentFeedPage + " из " + TotalFeedPages + " (" + _lastFilteredCount + " / " + Posts.Count + ")";
                }
                return "Стр. " + _currentFeedPage + " из " + TotalFeedPages + " (" + _lastFilteredCount + ")";
            }
        }

        public PostItem SelectedPost
        {
            get { return _selectedPost; }
            set { SetProperty(ref _selectedPost, value); }
        }

        public ICommand StartCommand { get; private set; }
        public ICommand StopCommand { get; private set; }
        public ICommand SaveCredentialsCommand { get; private set; }
        public ICommand ToggleLikeCommand { get; private set; }
        public ICommand TogglePinCommand { get; private set; }
        public ICommand DownloadPostCommand { get; private set; }
        public ICommand SetSortModeCommand { get; private set; }
        public ICommand SetMediaCategoryCommand { get; private set; }
        public ICommand SetOrientationCommand { get; private set; }
        public ICommand SetResolutionCommand { get; private set; }
        public ICommand SetMaxSizeFilterCommand { get; private set; }
        public ICommand ToggleCachedOnlyCommand { get; private set; }
        public ICommand ToggleAdvancedFiltersCommand { get; private set; }
        public ICommand ToggleFeedTagCommand { get; private set; }
        public ICommand ClearFeedTagFiltersCommand { get; private set; }
        public ICommand ApplySuggestionCommand { get; private set; }
        public ICommand ApplyHistoryCommand { get; private set; }
        public ICommand ClearSearchHistoryCommand { get; private set; }
        public ICommand RemoveSearchHistoryItemCommand { get; private set; }
        public ICommand ResetHistoryCommand { get; private set; }
        public ICommand PrevFeedPageCommand { get; private set; }
        public ICommand NextFeedPageCommand { get; private set; }
        public ICommand SaveCurrentPresetCommand { get; private set; }
        public ICommand ApplyPresetCommand { get; private set; }
        public ICommand DeletePresetCommand { get; private set; }
        public ICommand SearchByTagCommand { get; private set; }
        public ICommand SearchByOwnerCommand { get; private set; }

        public event Action<string> ActionFeedback;
        public event Action<string, Action> UndoableFeedback;
        public event Action RequestSwitchToHome;

        public HomeViewModel(
            Rule34Client apiClient,
            SqliteStorageService storageService,
            JsonSettingsService settingsService,
            AppSettings settings,
            Action onLibraryChanged)
        {
            _apiClient = apiClient;
            _storageService = storageService;
            _settingsService = settingsService;
            _settings = settings;
            _onLibraryChanged = onLibraryChanged;

            Posts = new ObservableCollection<PostItem>();
            DisplayedPosts = new ObservableCollection<PostItem>();
            FeedTagChips = new ObservableCollection<FeedTagChip>();
            SearchHistory = new ObservableCollection<string>();
            RecentSuggestions = new ObservableCollection<string>();
            SearchSuggestions = new ObservableCollection<string>();
            QuickSuggestions = new ObservableCollection<string>(
                new[] { "1girl", "cat", "animated", "video", "solo", "highres", "wallpaper", "dog" });

            if (_settings.SearchHistory != null)
            {
                foreach (string item in _settings.SearchHistory)
                {
                    if (!string.IsNullOrWhiteSpace(item) && !SearchHistory.Contains(item))
                    {
                        SearchHistory.Add(item.Trim());
                    }
                }
            }
            SearchHistory.CollectionChanged += (s, e) => RaisePropertyChanged(nameof(HasSearchHistory));

            SearchPresets = settings.SearchPresets ?? new ObservableCollection<SearchPreset>();
            _settings.SearchPresets = SearchPresets;

            _apiUserId = settings.ApiUserId ?? string.Empty;
            _apiKey = settings.ApiKeyPlain ?? string.Empty;
            _tags = string.Empty;
            _limit = settings.DefaultLimit > 0 ? settings.DefaultLimit : 24;
            _pages = settings.DefaultPages > 0 ? settings.DefaultPages : 1;
            _selectedSortMode = settings.DefaultSortMode;
            _selectedMediaCategory = settings.DefaultMediaCategory;
            _orientationFilter = OrientationFilter.All;
            _resolutionFilter = ResolutionFilter.All;
            _maxSizeFilter = MaxPostSizeFilter.All;
            _showCachedOnly = false;
            _isAdvancedFiltersExpanded = false;
            _statusMessage = "Введите тег и нажмите Enter или «Поиск».";
            _credentialsNotice = string.Empty;

            StartCommand = new RelayCommand(StartLoadingAsync, () => !IsLoading);
            StopCommand = new RelayCommand(StopLoading, () => IsLoading);
            SaveCredentialsCommand = new RelayCommand(SaveCredentials);
            ToggleLikeCommand = new RelayCommand(ToggleLike);
            TogglePinCommand = new RelayCommand(TogglePin);
            DownloadPostCommand = new RelayCommand(DownloadPostAsync);
            SetSortModeCommand = new RelayCommand(SetSortMode);
            SetMediaCategoryCommand = new RelayCommand(SetMediaCategory);
            SetOrientationCommand = new RelayCommand(SetOrientation);
            SetResolutionCommand = new RelayCommand(SetResolution);
            SetMaxSizeFilterCommand = new RelayCommand(SetMaxSizeFilter);
            ToggleCachedOnlyCommand = new RelayCommand(() => ShowCachedOnly = !ShowCachedOnly);
            ToggleAdvancedFiltersCommand = new RelayCommand(() => IsAdvancedFiltersExpanded = !IsAdvancedFiltersExpanded);
            ToggleFeedTagCommand = new RelayCommand(ToggleFeedTag);
            ClearFeedTagFiltersCommand = new RelayCommand(ClearFeedTagFilters);
            ApplySuggestionCommand = new RelayCommand(ApplySuggestion);
            ApplyHistoryCommand = new RelayCommand(ApplyHistory);
            ClearSearchHistoryCommand = new RelayCommand(ClearSearchHistory);
            RemoveSearchHistoryItemCommand = new RelayCommand(RemoveSearchHistoryItem);
            ResetHistoryCommand = new RelayCommand(ResetHistory);
            PrevFeedPageCommand = new RelayCommand(() => GoToFeedPage(_currentFeedPage - 1), () => CanPrevFeedPage);
            NextFeedPageCommand = new RelayCommand(() => GoToFeedPage(_currentFeedPage + 1), () => CanNextFeedPage);
            SaveCurrentPresetCommand = new RelayCommand(SaveCurrentPreset);
            ApplyPresetCommand = new RelayCommand(ApplyPreset);
            DeletePresetCommand = new RelayCommand(DeletePreset);
            SearchByTagCommand = new RelayCommand(SearchByTag);
            SearchByOwnerCommand = new RelayCommand(SearchByOwner);

            RefreshSuggestions();
        }

        public void RebuildAllMetaChips()
        {
            foreach (PostItem post in Posts)
            {
                post.RebuildMetaChips(_settings.CardFields);
            }
        }

        public void RefreshSuggestions()
        {
            string query = (Tags ?? string.Empty).Trim();
            string lastToken = query;
            int lastSpace = query.LastIndexOf(' ');
            if (lastSpace >= 0 && lastSpace < query.Length - 1)
            {
                lastToken = query.Substring(lastSpace + 1).Trim();
            }

            HashSet<string> recentSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RecentSuggestions.Clear();
            foreach (string item in SearchHistory)
            {
                string h = (item ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(h))
                {
                    continue;
                }
                if (string.IsNullOrEmpty(lastToken) ||
                    h.IndexOf(lastToken, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (recentSet.Add(h))
                    {
                        RecentSuggestions.Add(h);
                        if (RecentSuggestions.Count >= 5)
                        {
                            break;
                        }
                    }
                }
            }

            List<string> items = SmartTagHelper.GetSuggestions(Tags, null);
            SearchSuggestions.Clear();
            foreach (string s in items)
            {
                if (!recentSet.Contains(s))
                {
                    SearchSuggestions.Add(s);
                }
            }

            RaisePropertyChanged(nameof(HasRecentSuggestions));
            RaisePropertyChanged(nameof(HasTagSuggestions));
            RaisePropertyChanged(nameof(HasAnySuggestions));
            RaisePropertyChanged(nameof(ShowSuggestionsDivider));
        }

        public void JumpToPostPage(PostItem post)
        {
            if (post == null || Posts.Count == 0)
            {
                return;
            }
            int idx = Posts.IndexOf(post);
            if (idx >= 0)
            {
                int targetPage = (idx / FeedPageSize) + 1;
                if (targetPage != _currentFeedPage)
                {
                    GoToFeedPage(targetPage);
                }
            }
        }

        public void ApplyBlacklistFilter()
        {
            for (int i = Posts.Count - 1; i >= 0; i--)
            {
                if (SmartTagHelper.ContainsBlacklistedTag(Posts[i], _settings.BlacklistedTags))
                {
                    Posts.RemoveAt(i);
                }
            }
            RefreshFeedTagChips();
            GoToFeedPage(_currentFeedPage);
        }

        private void ToggleFeedTag(object parameter)
        {
            string tag = null;
            FeedTagChip chip = parameter as FeedTagChip;
            if (chip != null)
            {
                tag = chip.Tag;
            }
            else
            {
                tag = parameter as string;
            }
            if (string.IsNullOrWhiteSpace(tag))
            {
                return;
            }
            string clean = tag.Trim();
            int existingIdx = -1;
            for (int i = 0; i < _activeFeedTagFilters.Count; i++)
            {
                if (string.Equals(_activeFeedTagFilters[i], clean, StringComparison.OrdinalIgnoreCase))
                {
                    existingIdx = i;
                    break;
                }
            }
            if (existingIdx >= 0)
            {
                _activeFeedTagFilters.RemoveAt(existingIdx);
            }
            else
            {
                _activeFeedTagFilters.Add(clean);
            }
            RefreshFeedTagChips();
            GoToFeedPage(1);
            RaisePropertyChanged(nameof(HasActiveFeedTagFilters));
            RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
        }

        private void ClearFeedTagFilters()
        {
            if (_activeFeedTagFilters.Count == 0)
            {
                return;
            }
            _activeFeedTagFilters.Clear();
            RefreshFeedTagChips();
            GoToFeedPage(1);
            RaisePropertyChanged(nameof(HasActiveFeedTagFilters));
            RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
        }

        public void RefreshFeedTagChips()
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Posts.Count; i++)
            {
                PostItem post = Posts[i];
                if (post == null || string.IsNullOrWhiteSpace(post.Tags))
                {
                    continue;
                }
                string[] parts = post.Tags.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                HashSet<string> perPost = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int j = 0; j < parts.Length; j++)
                {
                    string t = parts[j].Trim();
                    if (string.IsNullOrEmpty(t) || !perPost.Add(t))
                    {
                        continue;
                    }
                    int c;
                    counts[t] = counts.TryGetValue(t, out c) ? c + 1 : 1;
                }
            }

            HashSet<string> activeSet = new HashSet<string>(_activeFeedTagFilters, StringComparer.OrdinalIgnoreCase);
            List<FeedTagChip> nextChips = new List<FeedTagChip>();

            // Keep active filter tags first so users can always untoggle them
            for (int i = 0; i < _activeFeedTagFilters.Count; i++)
            {
                string activeTag = _activeFeedTagFilters[i];
                int cnt;
                counts.TryGetValue(activeTag, out cnt);
                nextChips.Add(new FeedTagChip
                {
                    Tag = activeTag,
                    Count = cnt,
                    IsSelected = true
                });
            }

            foreach (KeyValuePair<string, int> pair in counts
                .Where(kv => !activeSet.Contains(kv.Key))
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(28))
            {
                nextChips.Add(new FeedTagChip
                {
                    Tag = pair.Key,
                    Count = pair.Value,
                    IsSelected = false
                });
            }

            FeedTagChips.Clear();
            for (int i = 0; i < nextChips.Count; i++)
            {
                FeedTagChips.Add(nextChips[i]);
            }

            RaisePropertyChanged(nameof(HasFeedTagChips));
            RaisePropertyChanged(nameof(HasActiveFeedTagFilters));
            RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
        }

        private List<PostItem> GetFilteredHomePosts()
        {
            List<PostItem> result = new List<PostItem>(Posts.Count);
            foreach (PostItem post in Posts)
            {
                if (!PassesClientFilters(post))
                {
                    continue;
                }
                result.Add(post);
            }
            return result;
        }

        private bool PassesClientFilters(PostItem post)
        {
            if (post == null)
            {
                return false;
            }
            if (SmartTagHelper.ContainsBlacklistedTag(post, _settings.BlacklistedTags))
            {
                return false;
            }
            if (_orientationFilter != OrientationFilter.All && post.Width > 0 && post.Height > 0)
            {
                if (post.AspectOrientation != _orientationFilter)
                {
                    return false;
                }
            }
            if (_resolutionFilter == ResolutionFilter.HdPlus)
            {
                if (Math.Max(post.Width, post.Height) < 1280)
                {
                    return false;
                }
            }
            else if (_resolutionFilter == ResolutionFilter.Uhd4K)
            {
                if (Math.Max(post.Width, post.Height) < 2560)
                {
                    return false;
                }
            }
            if (_maxSizeFilter != MaxPostSizeFilter.All && post.FileSizeBytes > 0)
            {
                long maxBytes = _maxSizeFilter == MaxPostSizeFilter.Under5Mb
                    ? 5L * 1024L * 1024L
                    : (_maxSizeFilter == MaxPostSizeFilter.Under15Mb
                        ? 15L * 1024L * 1024L
                        : 30L * 1024L * 1024L);
                if (post.FileSizeBytes > maxBytes)
                {
                    return false;
                }
            }
            if (_showCachedOnly)
            {
                bool cached = post.IsDownloaded || (post.IsVideo && post.IsVideoCached);
                if (!cached)
                {
                    return false;
                }
            }
            if (_activeFeedTagFilters.Count > 0)
            {
                string rawTags = post.Tags ?? string.Empty;
                if (string.IsNullOrWhiteSpace(rawTags))
                {
                    return false;
                }
                HashSet<string> postTagSet = new HashSet<string>(
                    rawTags.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
                    StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < _activeFeedTagFilters.Count; i++)
                {
                    if (!postTagSet.Contains(_activeFeedTagFilters[i]))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public void SyncPostCacheState(PostItem post)
        {
            if (post == null || !post.IsVideo)
            {
                return;
            }
            VideoStreamQuality eff = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
            string url = post.ResolveVideoUrl(eff);
            bool isCached = MediaCacheService.IsVideoCachedFast(url);
            bool isPinned = MediaCacheService.IsVideoPinned(url);
            post.IsVideoCached = isCached;
            post.IsPinnedInCache = isPinned;
            if (isCached)
            {
                post.IsVideoBuffering = false;
                post.CacheProgressPercent = 100.0;
            }
            else
            {
                double pct;
                if (MediaCacheService.TryGetVideoBufferingProgress(url, out pct))
                {
                    post.IsVideoBuffering = true;
                    post.CacheProgressPercent = pct;
                }
                else
                {
                    post.IsVideoBuffering = false;
                    post.CacheProgressPercent = 0.0;
                }
            }
        }

        public void RefreshAllCacheStates()
        {
            for (int i = 0; i < Posts.Count; i++)
            {
                SyncPostCacheState(Posts[i]);
            }
            if (_showCachedOnly)
            {
                GoToFeedPage(_currentFeedPage);
            }
        }

        public void GoToFeedPage(int page)
        {
            List<PostItem> filtered = GetFilteredHomePosts();
            _lastFilteredCount = filtered.Count;
            int total = filtered.Count == 0 ? 1 : (int)Math.Ceiling(filtered.Count / (double)FeedPageSize);
            int safePage = Math.Max(1, Math.Min(total, page));
            _currentFeedPage = safePage;

            DisplayedPosts.Clear();
            int start = (safePage - 1) * FeedPageSize;
            int end = Math.Min(filtered.Count, start + FeedPageSize);
            for (int i = start; i < end; i++)
            {
                SyncPostCacheState(filtered[i]);
                DisplayedPosts.Add(filtered[i]);
            }

            RaisePropertyChanged(nameof(CurrentFeedPage));
            RaisePropertyChanged(nameof(TotalFeedPages));
            RaisePropertyChanged(nameof(HasMultipleFeedPages));
            RaisePropertyChanged(nameof(CanPrevFeedPage));
            RaisePropertyChanged(nameof(CanNextFeedPage));
            RaisePropertyChanged(nameof(FeedPageInfo));
            RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
            CommandManager.InvalidateRequerySuggested();
        }

        public void RefreshVisiblePreviews()
        {
            if (DisplayedPosts == null || DisplayedPosts.Count == 0)
            {
                return;
            }
            List<PostItem> snapshot = DisplayedPosts.ToList();
            DisplayedPosts.Clear();
            for (int i = 0; i < snapshot.Count; i++)
            {
                DisplayedPosts.Add(snapshot[i]);
            }
        }

        public void PrefetchAdjacentPosts(PostItem current, IList<PostItem> list)
        {
            if (current == null || list == null || list.Count <= 1)
            {
                return;
            }
            int idx = list.IndexOf(current);
            if (idx < 0)
            {
                return;
            }
            int lookahead = Math.Max(_settings.EnableTurboStream ? 1 : 0, Math.Max(0, Math.Min(5, _settings.PlaylistPreloadCount)));
            VideoStreamQuality effQuality = MediaCacheService.GetEffectiveVideoQuality(_settings.PreferredVideoQuality);
            HashSet<long> queued = new HashSet<long>();
            queued.Add(current.Id);

            // Preload upcoming playlist items first, then previous item
            List<int> offsets = new List<int>();
            for (int step = 1; step <= lookahead; step++)
            {
                offsets.Add(step);
            }
            if (lookahead > 0)
            {
                offsets.Add(-1);
            }

            for (int i = 0; i < offsets.Count; i++)
            {
                int targetIdx = (idx + offsets[i] + list.Count) % list.Count;
                PostItem target = list[targetIdx];
                if (target != null && queued.Add(target.Id))
                {
                    PostItem captured = target;
                    string mediaUrl = captured.IsVideo ? captured.ResolveVideoUrl(effQuality) : captured.FileUrl;
                    Task.Run(() => MediaCacheService.PrefetchPostMediaAsync(
                        captured.PreviewUrl,
                        captured.SampleUrl,
                        mediaUrl,
                        captured.IsVideo,
                        CancellationToken.None));
                }
            }
        }

        private void SetOrientation(object parameter)
        {
            string key = parameter as string;
            OrientationFilter next = OrientationFilter.All;
            if (string.Equals(key, "Landscape", StringComparison.OrdinalIgnoreCase))
            {
                next = OrientationFilter.Landscape;
            }
            else if (string.Equals(key, "Portrait", StringComparison.OrdinalIgnoreCase))
            {
                next = OrientationFilter.Portrait;
            }
            else if (string.Equals(key, "Square", StringComparison.OrdinalIgnoreCase))
            {
                next = OrientationFilter.Square;
            }
            SelectedOrientation = next;
        }

        private void SetResolution(object parameter)
        {
            string key = parameter as string;
            ResolutionFilter next = ResolutionFilter.All;
            if (string.Equals(key, "HdPlus", StringComparison.OrdinalIgnoreCase))
            {
                next = ResolutionFilter.HdPlus;
            }
            else if (string.Equals(key, "Uhd4K", StringComparison.OrdinalIgnoreCase))
            {
                next = ResolutionFilter.Uhd4K;
            }
            SelectedResolution = next;
        }

        private void SetMaxSizeFilter(object parameter)
        {
            string key = parameter as string;
            MaxPostSizeFilter next = MaxPostSizeFilter.All;
            if (string.Equals(key, "Under5Mb", StringComparison.OrdinalIgnoreCase))
            {
                next = MaxPostSizeFilter.Under5Mb;
            }
            else if (string.Equals(key, "Under15Mb", StringComparison.OrdinalIgnoreCase))
            {
                next = MaxPostSizeFilter.Under15Mb;
            }
            else if (string.Equals(key, "Under30Mb", StringComparison.OrdinalIgnoreCase))
            {
                next = MaxPostSizeFilter.Under30Mb;
            }
            SelectedMaxSizeFilter = next;
        }

        private void SaveCurrentPreset()
        {
            string cleanTags = (Tags ?? string.Empty).Trim();
            string name = !string.IsNullOrEmpty(cleanTags) ? cleanTags : (SelectedMediaCategory.ToString() + " · " + SelectedSortMode.ToString());
            if (name.Length > 24)
            {
                name = name.Substring(0, 24) + "…";
            }
            SearchPreset preset = new SearchPreset(name, cleanTags, SelectedMediaCategory, SelectedSortMode);
            SearchPresets.Add(preset);
            _settings.SearchPresets = SearchPresets;
            _settingsService.Save(_settings);
            RaiseActionFeedback("Пресет сохранён: " + name);
        }

        private void ApplyPreset(object parameter)
        {
            SearchPreset preset = parameter as SearchPreset;
            if (preset == null)
            {
                return;
            }
            Tags = preset.Tags ?? string.Empty;
            SelectedMediaCategory = preset.Category;
            SelectedSortMode = preset.SortMode;
            if (StartCommand.CanExecute(null))
            {
                StartCommand.Execute(null);
            }
        }

        private void DeletePreset(object parameter)
        {
            SearchPreset preset = parameter as SearchPreset;
            if (preset == null)
            {
                return;
            }
            if (SearchPresets.Remove(preset))
            {
                _settings.SearchPresets = SearchPresets;
                _settingsService.Save(_settings);
                RaiseActionFeedback("Пресет удалён: " + preset.Name);
            }
        }

        private void SearchByTag(object parameter)
        {
            string tag = parameter as string;
            if (string.IsNullOrWhiteSpace(tag))
            {
                return;
            }
            Tags = tag.Trim();
            Action switchHome = RequestSwitchToHome;
            if (switchHome != null)
            {
                switchHome();
            }
            if (StartCommand.CanExecute(null))
            {
                StartCommand.Execute(null);
            }
        }

        private void SearchByOwner(object parameter)
        {
            string owner = parameter as string;
            if (string.IsNullOrWhiteSpace(owner) || string.Equals(owner, "unknown", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            Tags = "user:" + owner.Trim();
            Action switchHome = RequestSwitchToHome;
            if (switchHome != null)
            {
                switchHome();
            }
            if (StartCommand.CanExecute(null))
            {
                StartCommand.Execute(null);
            }
        }

        public async Task AppendNextApiPageAsync()
        {
            if (!_settings.EnableInfiniteScroll || IsLoading || _isAppendingPage || _lastHitEnd || string.IsNullOrWhiteSpace(_lastQuerySignature))
            {
                return;
            }
            _isAppendingPage = true;
            try
            {
                int nextPage;
                if (!_nextPageByQuery.TryGetValue(_lastQuerySignature, out nextPage))
                {
                    return;
                }
                string apiTags = !string.IsNullOrEmpty(_lastApiTags)
                    ? _lastApiTags
                    : SmartTagHelper.BuildApiTags(Tags, SelectedSortMode, SelectedMediaCategory, _settings.BlacklistedTags);
                int reqLimit = _lastRequestedLimit > 0 ? _lastRequestedLimit : Math.Max(1, Math.Min(100, Limit));
                List<PostItem> fetched = await _apiClient.FetchPageAsync(ApiUserId, ApiKey, apiTags, reqLimit, nextPage, CancellationToken.None);
                if (fetched.Count == 0)
                {
                    _lastHitEnd = true;
                    return;
                }
                HashSet<long> likedIds = new HashSet<long>(_storageService.GetLikedPosts().Select(p => p.Id));
                HashSet<long> downloadedIds = new HashSet<long>(_storageService.GetDownloadedPosts().Select(p => p.Id));
                HashSet<long> viewedIds = _storageService.GetViewedIds();
                Dictionary<long, int> ratings = _storageService.GetAllPostRatings();
                Dictionary<long, string> pinnedDates = _storageService.GetPinnedDates();
                HashSet<long> existingIds = new HashSet<long>(Posts.Select(p => p.Id));
                List<long> newlySeen = new List<long>();
                int added = 0;

                foreach (PostItem post in fetched)
                {
                    if (existingIds.Contains(post.Id) || SmartTagHelper.ContainsBlacklistedTag(post, _settings.BlacklistedTags))
                    {
                        continue;
                    }
                    if (SelectedMediaCategory == MediaCategory.Video && !post.IsVideo)
                    {
                        continue;
                    }
                    if (SelectedMediaCategory == MediaCategory.Photo && post.IsVideo)
                    {
                        continue;
                    }
                    post.IsLiked = likedIds.Contains(post.Id);
                    post.IsDownloaded = downloadedIds.Contains(post.Id);
                    post.IsViewed = viewedIds.Contains(post.Id);
                    string pinnedUtc;
                    if (pinnedDates.TryGetValue(post.Id, out pinnedUtc))
                    {
                        post.IsPinned = true;
                        post.PinnedUtc = pinnedUtc;
                    }
                    int stars;
                    if (ratings.TryGetValue(post.Id, out stars))
                    {
                        post.UserRating = stars;
                    }
                    post.StatusText = post.IsDownloaded ? "Скачано" : (post.IsLiked ? "В избранном" : "Готово");
                    SyncPostCacheState(post);
                    post.RebuildMetaChips(_settings.CardFields);
                    Posts.Add(post);
                    if (PassesClientFilters(post))
                    {
                        DisplayedPosts.Add(post);
                    }
                    newlySeen.Add(post.Id);
                    added++;
                }

                if (fetched.Count < reqLimit)
                {
                    _lastHitEnd = true;
                    _nextPageByQuery[_lastQuerySignature] = 0;
                }
                else
                {
                    _nextPageByQuery[_lastQuerySignature] = nextPage + 1;
                }

                if (_settings.SkipHistory && newlySeen.Count > 0)
                {
                    _storageService.AddHistoryIds(newlySeen);
                }
                if (added > 0)
                {
                    RefreshFeedTagChips();
                    _lastFilteredCount = GetFilteredHomePosts().Count;
                    RaisePropertyChanged(nameof(TotalFeedPages));
                    RaisePropertyChanged(nameof(HasMultipleFeedPages));
                    RaisePropertyChanged(nameof(CanNextFeedPage));
                    RaisePropertyChanged(nameof(FeedPageInfo));
                    RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
                    StatusMessage = "Подгружено ещё: " + added + " (всего: " + Posts.Count + ")";
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _isAppendingPage = false;
            }
        }

        private void SetSortMode(object parameter)
        {
            string key = parameter as string;
            SortMode next = SortMode.Newest;
            if (string.Equals(key, "Popular", StringComparison.OrdinalIgnoreCase))
            {
                next = SortMode.Popular;
            }
            else if (string.Equals(key, "MostLiked", StringComparison.OrdinalIgnoreCase))
            {
                next = SortMode.MostLiked;
            }
            else if (string.Equals(key, "MostViewed", StringComparison.OrdinalIgnoreCase))
            {
                next = SortMode.MostViewed;
            }
            SelectedSortMode = next;
        }

        private void SetMediaCategory(object parameter)
        {
            string key = parameter as string;
            MediaCategory next = MediaCategory.All;
            if (string.Equals(key, "Photo", StringComparison.OrdinalIgnoreCase))
            {
                next = MediaCategory.Photo;
            }
            else if (string.Equals(key, "Video", StringComparison.OrdinalIgnoreCase))
            {
                next = MediaCategory.Video;
            }
            SelectedMediaCategory = next;
        }

        private void ApplySuggestion(object parameter)
        {
            string suggestion = parameter as string;
            if (string.IsNullOrWhiteSpace(suggestion))
            {
                return;
            }
            Tags = suggestion.Trim();
            IsSuggestionsOpen = false;
            if (StartCommand.CanExecute(null))
            {
                StartCommand.Execute(null);
            }
        }

        private void ApplyHistory(object parameter)
        {
            string query = parameter as string;
            if (string.IsNullOrWhiteSpace(query))
            {
                return;
            }
            Tags = query.Trim();
            IsSuggestionsOpen = false;
            if (StartCommand.CanExecute(null))
            {
                StartCommand.Execute(null);
            }
        }

        private void RemoveSearchHistoryItem(object parameter)
        {
            string target = (parameter as string ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(target))
            {
                return;
            }
            bool removed = false;
            for (int i = SearchHistory.Count - 1; i >= 0; i--)
            {
                if (string.Equals(SearchHistory[i], target, StringComparison.OrdinalIgnoreCase))
                {
                    SearchHistory.RemoveAt(i);
                    removed = true;
                }
            }
            if (!removed)
            {
                return;
            }
            if (_settings.SearchHistory != null)
            {
                for (int i = _settings.SearchHistory.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_settings.SearchHistory[i], target, StringComparison.OrdinalIgnoreCase))
                    {
                        _settings.SearchHistory.RemoveAt(i);
                    }
                }
            }
            _settingsService.Save(_settings);
            RefreshSuggestions();
        }

        private void ClearSearchHistory()
        {
            List<string> backup = new List<string>(SearchHistory);
            SearchHistory.Clear();
            if (_settings.SearchHistory != null)
            {
                _settings.SearchHistory.Clear();
            }
            _settingsService.Save(_settings);
            RefreshSuggestions();
            StatusMessage = "История поиска очищена.";
            Action<string, Action> undoHandler = UndoableFeedback;
            if (undoHandler != null && backup.Count > 0)
            {
                undoHandler("История поиска очищена", () =>
                {
                    SearchHistory.Clear();
                    if (_settings.SearchHistory == null)
                    {
                        _settings.SearchHistory = new ObservableCollection<string>();
                    }
                    _settings.SearchHistory.Clear();
                    foreach (string s in backup)
                    {
                        SearchHistory.Add(s);
                        _settings.SearchHistory.Add(s);
                    }
                    _settingsService.Save(_settings);
                    RefreshSuggestions();
                });
            }
        }

        private void ResetHistory()
        {
            _lastClearedHistoryIds = _storageService.GetHistoryIds().ToList();
            _storageService.ClearHistoryIds();
            _nextPageByQuery.Clear();
            StatusMessage = "История выдачи сброшена — следующий поиск начнётся с новых страниц.";
            Action<string, Action> undoHandler = UndoableFeedback;
            if (undoHandler != null && _lastClearedHistoryIds.Count > 0)
            {
                List<long> snapshot = new List<long>(_lastClearedHistoryIds);
                undoHandler("История выдачи сброшена", () =>
                {
                    _storageService.RestoreHistoryIds(snapshot);
                    StatusMessage = "История выдачи восстановлена (" + snapshot.Count + ").";
                });
            }
        }

        private void RecordSearchHistory(string rawQuery)
        {
            string cleaned = (rawQuery ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                return;
            }

            for (int i = SearchHistory.Count - 1; i >= 0; i--)
            {
                if (string.Equals(SearchHistory[i], cleaned, StringComparison.OrdinalIgnoreCase))
                {
                    SearchHistory.RemoveAt(i);
                }
            }
            SearchHistory.Insert(0, cleaned);
            while (SearchHistory.Count > MaxSearchHistoryItems)
            {
                SearchHistory.RemoveAt(SearchHistory.Count - 1);
            }

            if (_settings.SearchHistory == null)
            {
                _settings.SearchHistory = new ObservableCollection<string>();
            }
            _settings.SearchHistory.Clear();
            foreach (string h in SearchHistory)
            {
                _settings.SearchHistory.Add(h);
            }
            _settingsService.Save(_settings);
            RefreshSuggestions();
        }

        private void SaveCredentials()
        {
            _settings.ApiUserId = (ApiUserId ?? string.Empty).Trim();
            _settings.ApiKeyPlain = (ApiKey ?? string.Empty).Trim();
            _settings.DefaultLimit = Limit;
            _settings.DefaultPages = Pages;
            _settingsService.Save(_settings);
            CredentialsNotice = "Ключ сохранён (DPAPI)";
            StatusMessage = "Учётные данные API защищены через DPAPI и сохранены.";
        }

        private async Task StartLoadingAsync()
        {
            if (IsLoading)
            {
                return;
            }

            IsSuggestionsOpen = false;
            RecordSearchHistory(Tags);

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            IsLoading = true;
            ProgressValue = 4.0;
            Posts.Clear();
            DisplayedPosts.Clear();
            _activeFeedTagFilters.Clear();
            FeedTagChips.Clear();
            _lastFilteredCount = 0;
            _currentFeedPage = 1;
            RaisePropertyChanged(nameof(HasFeedTagChips));
            RaisePropertyChanged(nameof(HasActiveFeedTagFilters));
            RaisePropertyChanged(nameof(ActiveFeedTagFilterSummary));
            RaisePropertyChanged(nameof(FeedPageInfo));
            RaisePropertyChanged(nameof(HasMultipleFeedPages));

            string apiTags = SmartTagHelper.BuildApiTags(Tags, SelectedSortMode, SelectedMediaCategory, _settings.BlacklistedTags);
            string normalizedInput = SmartTagHelper.NormalizeTags(Tags);
            string querySignature = apiTags + "|L=" + Limit;
            _lastApiTags = apiTags;
            _lastHitEnd = false;
            _lastQuerySignature = querySignature;
            _lastRequestedLimit = Math.Max(1, Math.Min(100, Limit));

            StatusMessage = string.IsNullOrWhiteSpace(normalizedInput)
                ? "Поиск новых постов..."
                : "Поиск новых постов: " + normalizedInput + "...";

            try
            {
                bool skipHistory = _settings.SkipHistory;
                bool isExplicitTagQuery = !string.IsNullOrWhiteSpace(normalizedInput);

                HashSet<long> likedIds = new HashSet<long>(_storageService.GetLikedPosts().Select(p => p.Id));
                HashSet<long> downloadedIds = new HashSet<long>(_storageService.GetDownloadedPosts().Select(p => p.Id));
                HashSet<long> viewedIds = _storageService.GetViewedIds();
                Dictionary<long, int> ratings = _storageService.GetAllPostRatings();
                Dictionary<long, string> pinnedDates = _storageService.GetPinnedDates();
                HashSet<long> historyIds = skipHistory ? _storageService.GetHistoryIds() : new HashSet<long>();
                List<long> newlySeen = new List<long>();
                List<PostItem> historySkippedPosts = new List<PostItem>();
                HashSet<long> addedInBatch = new HashSet<long>();
                HashSet<long> fallbackIds = new HashSet<long>();

                int requestedLimit = Math.Max(1, Math.Min(100, Limit));
                int requestedPages = Math.Max(1, Math.Min(20, Pages));
                int targetCount = requestedLimit * requestedPages;
                int maxApiPagesToScan = Math.Min(40, Math.Max(requestedPages + 15, requestedPages * 4));

                int startPage;
                if (!_nextPageByQuery.TryGetValue(querySignature, out startPage))
                {
                    startPage = 0;
                }

                int added = 0;
                int skippedByHistory = 0;
                int skippedByBlacklist = 0;
                int fetchedTotal = 0;
                int pagesScanned = 0;
                int nextCursor = startPage;
                bool hitEnd = false;
                bool showedHistoryFallback = false;

                while (added < targetCount && pagesScanned < maxApiPagesToScan)
                {
                    token.ThrowIfCancellationRequested();
                    int apiPage = startPage + pagesScanned;
                    pagesScanned++;
                    nextCursor = apiPage + 1;

                    StatusMessage = "Загрузка стр. " + (apiPage + 1) + " · найдено новых: " + added + " / " + targetCount + "...";

                    List<PostItem> fetched = await _apiClient.FetchPageAsync(
                        ApiUserId,
                        ApiKey,
                        apiTags,
                        requestedLimit,
                        apiPage,
                        token);

                    if (fetched.Count == 0)
                    {
                        hitEnd = true;
                        break;
                    }

                    fetchedTotal += fetched.Count;

                    foreach (PostItem post in fetched)
                    {
                        token.ThrowIfCancellationRequested();

                        if (SelectedMediaCategory == MediaCategory.Video && !post.IsVideo)
                        {
                            continue;
                        }
                        if (SelectedMediaCategory == MediaCategory.Photo && post.IsVideo)
                        {
                            continue;
                        }

                        if (addedInBatch.Contains(post.Id))
                        {
                            continue;
                        }

                        if (SmartTagHelper.ContainsBlacklistedTag(post, _settings.BlacklistedTags))
                        {
                            skippedByBlacklist++;
                            continue;
                        }

                        post.IsLiked = likedIds.Contains(post.Id);
                        post.IsDownloaded = downloadedIds.Contains(post.Id);
                        post.IsViewed = viewedIds.Contains(post.Id);
                        string pinnedUtc;
                        if (pinnedDates.TryGetValue(post.Id, out pinnedUtc))
                        {
                            post.IsPinned = true;
                            post.PinnedUtc = pinnedUtc;
                        }
                        int stars;
                        if (ratings.TryGetValue(post.Id, out stars))
                        {
                            post.UserRating = stars;
                        }
                        post.StatusText = post.IsDownloaded ? "Скачано" : (post.IsLiked ? "В избранном" : "Готово");

                        if (skipHistory && historyIds.Contains(post.Id))
                        {
                            skippedByHistory++;
                            if (isExplicitTagQuery && historySkippedPosts.Count < targetCount && fallbackIds.Add(post.Id))
                            {
                                historySkippedPosts.Add(post);
                            }
                            continue;
                        }

                        SyncPostCacheState(post);
                        post.RebuildMetaChips(_settings.CardFields);

                        Posts.Add(post);
                        addedInBatch.Add(post.Id);
                        newlySeen.Add(post.Id);
                        added++;

                        if (added >= targetCount)
                        {
                            break;
                        }
                    }

                    ProgressValue = Math.Min(96.0, (added / (double)targetCount) * 100.0);
                    if (fetched.Count < requestedLimit)
                    {
                        hitEnd = true;
                        break;
                    }
                }

                // If an explicit tag search (e.g. sh4rkle_(artist)) returned posts that were ALL
                // hidden solely by local historyIds deduplication, show them instead of an empty grid.
                if (added == 0 && isExplicitTagQuery && historySkippedPosts.Count > 0 && hitEnd)
                {
                    showedHistoryFallback = true;
                    foreach (PostItem post in historySkippedPosts)
                    {
                        SyncPostCacheState(post);
                        post.RebuildMetaChips(_settings.CardFields);
                        Posts.Add(post);
                        added++;
                    }
                }

                _lastHitEnd = hitEnd;
                if (hitEnd && added == 0 && startPage > 0)
                {
                    _nextPageByQuery[querySignature] = 0;
                }
                else
                {
                    _nextPageByQuery[querySignature] = hitEnd ? 0 : nextCursor;
                }

                if (skipHistory && newlySeen.Count > 0)
                {
                    _storageService.AddHistoryIds(newlySeen);
                }

                RefreshFeedTagChips();
                GoToFeedPage(1);

                System.Diagnostics.Debug.WriteLine(string.Format(
                    "[HomeViewModel] Search done | raw='{0}' | apiTags='{1}' | fetched={2} | added={3} | displayed={4} | skippedHistory={5} | skippedBlacklist={6} | fallback={7} | hitEnd={8}",
                    Tags ?? string.Empty,
                    apiTags,
                    fetchedTotal,
                    added,
                    DisplayedPosts.Count,
                    skippedByHistory,
                    skippedByBlacklist,
                    showedHistoryFallback,
                    hitEnd));

                int preloadCount = Math.Max(_settings.EnableTurboStream ? 1 : 0, Math.Max(0, Math.Min(5, _settings.PlaylistPreloadCount)));
                if (preloadCount > 0)
                {
                    MediaCacheService.PrewarmFeedVideos(DisplayedPosts.ToList(), preloadCount);
                }
                ProgressValue = 100.0;

                if (Posts.Count > 0 && DisplayedPosts.Count == 0)
                {
                    StatusMessage = "Получено постов: " + Posts.Count + ", но активные фильтры клиента скрыли все результаты. Сбросьте фильтры.";
                }
                else if (showedHistoryFallback)
                {
                    StatusMessage = "Показаны ранее просмотренные посты по тегу «" + normalizedInput + "»: " + added + " (нажмите «Сброс» для очистки истории).";
                }
                else if (added == 0 && skippedByHistory > 0)
                {
                    if (hitEnd)
                    {
                        StatusMessage = "Новых постов по этому запросу больше нет (пропущено уже показанных: " + skippedByHistory + "). Нажмите «Сброс», чтобы начать заново.";
                    }
                    else
                    {
                        StatusMessage = "На проверенных страницах (" + pagesScanned + ", пропущено уже показанных: " + skippedByHistory + ") новых постов не нашлось. Нажмите поиск ещё раз, чтобы продолжить со стр. " + (nextCursor + 1) + ", или «Сброс», чтобы начать заново.";
                    }
                }
                else if (fetchedTotal == 0)
                {
                    string q = (Tags ?? string.Empty).Trim();
                    StatusMessage = string.IsNullOrEmpty(q)
                        ? "API вернул 0 записей."
                        : "По запросу «" + q + "» записей не найдено.";
                }
                else if (!string.IsNullOrWhiteSpace(Tags) &&
                         !string.Equals(Tags.Trim(), normalizedInput, StringComparison.OrdinalIgnoreCase) &&
                         !string.IsNullOrWhiteSpace(normalizedInput))
                {
                    StatusMessage = "Найдено новых: " + added + " (умный поиск: «" + Tags.Trim() + "» → " + normalizedInput + ")";
                }
                else if (skippedByHistory > 0)
                {
                    StatusMessage = "Найдено новых постов: " + added + " (пропущено ранее показанных: " + skippedByHistory + ")";
                }
                else
                {
                    StatusMessage = "Найдено новых постов: " + added;
                }
            }
            catch (OperationCanceledException)
            {
                RefreshFeedTagChips();
                GoToFeedPage(1);
                StatusMessage = "Поиск остановлен (" + Posts.Count + " записей).";
            }
            catch (Exception ex)
            {
                StatusMessage = "Ошибка запроса: " + ex.Message;
            }
            finally
            {
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
                IsLoading = false;
            }
        }

        private void StopLoading()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
            }
        }

        private void RaiseActionFeedback(string message)
        {
            Action<string> handler = ActionFeedback;
            if (handler != null)
            {
                handler(message);
            }
        }

        private void ToggleLike(object parameter)
        {
            PostItem post = parameter as PostItem;
            if (post == null)
            {
                return;
            }
            post.IsLiked = !post.IsLiked;
            post.StatusText = post.IsLiked ? "В избранном" : (post.IsDownloaded ? "Скачано" : "Готово");
            _storageService.SetLiked(post, post.IsLiked);
            SoundEffectService.Play(post.IsLiked ? UiSoundKind.Like : UiSoundKind.Unlike);
            if (_onLibraryChanged != null)
            {
                _onLibraryChanged();
            }
            RaiseActionFeedback(post.IsLiked ? "Добавлено в избранное" : "Удалено из избранного");
        }

        private void TogglePin(object parameter)
        {
            PostItem post = parameter as PostItem;
            if (post == null)
            {
                return;
            }
            bool nextPinned = !post.IsPinned;
            _storageService.SetPinned(post, nextPinned);
            if (_onLibraryChanged != null)
            {
                _onLibraryChanged();
            }
            SoundEffectService.Play(nextPinned ? UiSoundKind.Like : UiSoundKind.Unlike);
            RaiseActionFeedback(nextPinned ? ("Закреплено: " + post.DisplayId) : ("Откреплено: " + post.DisplayId));
        }

        private async Task DownloadPostAsync(object parameter)
        {
            PostItem post = parameter as PostItem;
            if (post == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_settings.DownloadFolder))
            {
                string msg = "Сначала выберите папку сохранения во вкладке «Скачанные».";
                StatusMessage = msg;
                RaiseActionFeedback(msg);
                return;
            }

            try
            {
                post.StatusText = "Скачивание...";
                RaiseActionFeedback("Скачивание " + post.DisplayId + "...");
                CancellationToken token = _cts != null ? _cts.Token : CancellationToken.None;
                await _apiClient.DownloadMediaAsync(post, _settings.DownloadFolder, token, _settings.MaxDownloadSizeMb);
                _storageService.SaveDownloadedPost(post);
                post.RebuildMetaChips(_settings.CardFields);
                SoundEffectService.Play(UiSoundKind.Download);
                if (_onLibraryChanged != null)
                {
                    _onLibraryChanged();
                }
                StatusMessage = "Сохранено: " + post.DisplayId + " (" + post.FileSizeText + ")";
                RaiseActionFeedback("Сохранено: " + post.DisplayId + " · " + post.FileSizeText);
            }
            catch (Exception ex)
            {
                post.StatusText = "Ошибка";
                SoundEffectService.Play(UiSoundKind.Error);
                StatusMessage = "Не удалось скачать " + post.DisplayId + ": " + ex.Message;
                RaiseActionFeedback("Ошибка: " + ex.Message);
            }
        }
    }
}
