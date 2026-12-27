using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Rorno.Models
{
    public class PostMetaChip
    {
        public string Label { get; set; }
        public string Value { get; set; }

        public PostMetaChip(string label, string value)
        {
            Label = label ?? string.Empty;
            Value = value ?? string.Empty;
        }
    }

    public class PostItem : INotifyPropertyChanged
    {
        private long _id;
        private string _owner;
        private string _tags;
        private string _previewUrl;
        private string _fileUrl;
        private string _localPath;
        private string _rating;
        private string _statusText;
        private string _createdAtText;
        private int _width;
        private int _height;
        private int _score;
        private bool _isVideo;
        private bool _isLiked;
        private bool _isDownloaded;
        private bool _isViewed;
        private long _fileSizeBytes;
        private int _userRating;
        private string _matchHint;
        private bool _isVideoCached;
        private bool _isVideoBuffering;
        private double _cacheProgressPercent;
        private bool _isPinnedInCache;
        private bool _isPinned;
        private string _pinnedUtc;
        private MediaColorLabel _colorLabel;
        private string _userNote;
        private bool _isInQueue;
        private ObservableCollection<PostMetaChip> _metaChips;

        public string Codec { get; set; }
        public string ColorSpace { get; set; }
        public string CameraModel { get; set; }
        public int Fps { get; set; }
        public double BitrateMbps { get; set; }

        public MediaColorLabel ColorLabel
        {
            get { return _colorLabel; }
            set { SetField(ref _colorLabel, value); }
        }

        public string UserNote
        {
            get { return _userNote; }
            set { SetField(ref _userNote, value); }
        }

        public bool IsInQueue
        {
            get { return _isInQueue; }
            set { SetField(ref _isInQueue, value); }
        }

        public long Id
        {
            get { return _id; }
            set
            {
                if (SetField(ref _id, value))
                {
                    RaisePropertyChanged(nameof(DisplayId));
                }
            }
        }

        public string DisplayId
        {
            get { return "#" + _id.ToString(); }
        }

        public string Owner
        {
            get { return _owner; }
            set { SetField(ref _owner, value); }
        }

        public string Tags
        {
            get { return _tags; }
            set { SetField(ref _tags, value); }
        }

        public string PreviewUrl
        {
            get { return _previewUrl; }
            set { SetField(ref _previewUrl, value); }
        }

        public string FileUrl
        {
            get { return _fileUrl; }
            set { SetField(ref _fileUrl, value); }
        }

        public string SampleUrl { get; set; }
        public string VideoUrl1080p { get; set; }
        public string VideoUrl720p { get; set; }
        public string VideoUrl480p { get; set; }

        public bool HasMultipleVideoQualities
        {
            get
            {
                int count = 0;
                if (!string.IsNullOrWhiteSpace(VideoUrl1080p)) count++;
                if (!string.IsNullOrWhiteSpace(VideoUrl720p)) count++;
                if (!string.IsNullOrWhiteSpace(VideoUrl480p)) count++;
                return count >= 2;
            }
        }

        public string ResolveVideoUrl(VideoStreamQuality preferred)
        {
            if (!IsVideo)
            {
                return FileUrl ?? string.Empty;
            }
            string candidate = string.Empty;
            switch (preferred)
            {
                case VideoStreamQuality.P480:
                    candidate = !string.IsNullOrWhiteSpace(VideoUrl480p) ? VideoUrl480p
                        : (!string.IsNullOrWhiteSpace(VideoUrl720p) ? VideoUrl720p : VideoUrl1080p);
                    break;
                case VideoStreamQuality.P720:
                    candidate = !string.IsNullOrWhiteSpace(VideoUrl720p) ? VideoUrl720p
                        : (!string.IsNullOrWhiteSpace(VideoUrl480p) ? VideoUrl480p : VideoUrl1080p);
                    break;
                case VideoStreamQuality.P1080:
                default:
                    candidate = !string.IsNullOrWhiteSpace(VideoUrl1080p) ? VideoUrl1080p
                        : (!string.IsNullOrWhiteSpace(VideoUrl720p) ? VideoUrl720p : VideoUrl480p);
                    break;
            }
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
            return FileUrl ?? string.Empty;
        }

        public string LocalPath
        {
            get { return _localPath; }
            set { SetField(ref _localPath, value); }
        }

        public string Rating
        {
            get { return _rating; }
            set { SetField(ref _rating, value); }
        }

        public string StatusText
        {
            get { return _statusText; }
            set { SetField(ref _statusText, value); }
        }

        public string CreatedAtText
        {
            get { return _createdAtText; }
            set { SetField(ref _createdAtText, value); }
        }

        public int Width
        {
            get { return _width; }
            set
            {
                if (SetField(ref _width, value))
                {
                    RaisePropertyChanged(nameof(ResolutionText));
                }
            }
        }

        public int Height
        {
            get { return _height; }
            set
            {
                if (SetField(ref _height, value))
                {
                    RaisePropertyChanged(nameof(ResolutionText));
                }
            }
        }

        public string ResolutionText
        {
            get
            {
                if (_width <= 0 || _height <= 0)
                {
                    return "—";
                }
                return _width + "×" + _height;
            }
        }

        public int Score
        {
            get { return _score; }
            set { SetField(ref _score, value); }
        }

        public bool IsVideo
        {
            get { return _isVideo; }
            set
            {
                if (SetField(ref _isVideo, value))
                {
                    RaisePropertyChanged(nameof(MediaKindLabel));
                }
            }
        }

        public string MediaKindLabel
        {
            get { return _isVideo ? "VIDEO" : "PHOTO"; }
        }

        public bool IsLiked
        {
            get { return _isLiked; }
            set { SetField(ref _isLiked, value); }
        }

        public bool IsDownloaded
        {
            get { return _isDownloaded; }
            set { SetField(ref _isDownloaded, value); }
        }

        public bool IsViewed
        {
            get { return _isViewed; }
            set { SetField(ref _isViewed, value); }
        }

        public bool IsVideoCached
        {
            get { return _isVideoCached; }
            set
            {
                if (SetField(ref _isVideoCached, value))
                {
                    RaisePropertyChanged(nameof(ShowCacheBar));
                    RaisePropertyChanged(nameof(CacheBarProgress));
                }
            }
        }

        public bool IsVideoBuffering
        {
            get { return _isVideoBuffering; }
            set
            {
                if (SetField(ref _isVideoBuffering, value))
                {
                    RaisePropertyChanged(nameof(ShowCacheBar));
                }
            }
        }

        public double CacheProgressPercent
        {
            get { return _cacheProgressPercent; }
            set
            {
                double clamped = Math.Max(0.0, Math.Min(100.0, value));
                if (SetField(ref _cacheProgressPercent, clamped))
                {
                    RaisePropertyChanged(nameof(CacheBarProgress));
                }
            }
        }

        public bool ShowCacheBar
        {
            get { return _isVideo && (_isVideoCached || _isVideoBuffering); }
        }

        public double CacheBarProgress
        {
            get { return _isVideoCached ? 100.0 : _cacheProgressPercent; }
        }

        public bool IsPinnedInCache
        {
            get { return _isPinnedInCache; }
            set { SetField(ref _isPinnedInCache, value); }
        }

        public bool IsPinned
        {
            get { return _isPinned; }
            set
            {
                if (SetField(ref _isPinned, value))
                {
                    RaisePropertyChanged(nameof(PinActionLabel));
                }
            }
        }

        public string PinnedUtc
        {
            get { return _pinnedUtc; }
            set { SetField(ref _pinnedUtc, value); }
        }

        public string PinActionLabel
        {
            get { return _isPinned ? "Открепить" : "Закрепить"; }
        }

        public long FileSizeBytes
        {
            get { return _fileSizeBytes; }
            set
            {
                if (SetField(ref _fileSizeBytes, value))
                {
                    RaisePropertyChanged(nameof(FileSizeText));
                }
            }
        }

        public string FileSizeText
        {
            get
            {
                if (_fileSizeBytes <= 0)
                {
                    return "—";
                }
                double kb = _fileSizeBytes / 1024.0;
                if (kb < 1024.0)
                {
                    return kb.ToString("0") + " КБ";
                }
                return (_fileSizeBytes / (1024.0 * 1024.0)).ToString("0.0") + " МБ";
            }
        }

        public int UserRating
        {
            get { return _userRating; }
            set
            {
                int clamped = Math.Max(0, Math.Min(5, value));
                if (SetField(ref _userRating, clamped))
                {
                    RaisePropertyChanged(nameof(Star1Filled));
                    RaisePropertyChanged(nameof(Star2Filled));
                    RaisePropertyChanged(nameof(Star3Filled));
                    RaisePropertyChanged(nameof(Star4Filled));
                    RaisePropertyChanged(nameof(Star5Filled));
                    RaisePropertyChanged(nameof(UserRatingLabel));
                }
            }
        }

        public bool Star1Filled { get { return _userRating >= 1; } }
        public bool Star2Filled { get { return _userRating >= 2; } }
        public bool Star3Filled { get { return _userRating >= 3; } }
        public bool Star4Filled { get { return _userRating >= 4; } }
        public bool Star5Filled { get { return _userRating >= 5; } }
        public string UserRatingLabel { get { return _userRating > 0 ? (_userRating + "★") : string.Empty; } }

        public string MatchHint
        {
            get { return _matchHint; }
            set
            {
                if (SetField(ref _matchHint, value))
                {
                    RaisePropertyChanged(nameof(HasMatchHint));
                }
            }
        }

        public bool HasMatchHint { get { return !string.IsNullOrWhiteSpace(_matchHint); } }

        public string FormatBadge
        {
            get
            {
                string src = !string.IsNullOrWhiteSpace(_localPath) ? _localPath : _fileUrl;
                if (!string.IsNullOrWhiteSpace(src))
                {
                    string clean = src.Split('?')[0];
                    int dot = clean.LastIndexOf('.');
                    if (dot >= 0 && dot < clean.Length - 1)
                    {
                        string ext = clean.Substring(dot + 1).ToUpperInvariant();
                        if (ext.Length >= 2 && ext.Length <= 5)
                        {
                            if (ext == "JPEG")
                            {
                                return "JPG";
                            }
                            return ext;
                        }
                    }
                }
                return _isVideo ? "MP4" : "JPG";
            }
        }

        public OrientationFilter AspectOrientation
        {
            get
            {
                if (_width <= 0 || _height <= 0)
                {
                    return OrientationFilter.All;
                }
                double ratio = _width / (double)_height;
                if (ratio >= 1.15)
                {
                    return OrientationFilter.Landscape;
                }
                if (ratio <= 0.87)
                {
                    return OrientationFilter.Portrait;
                }
                return OrientationFilter.Square;
            }
        }

        public List<string> TagList
        {
            get
            {
                List<string> list = new List<string>();
                if (string.IsNullOrWhiteSpace(_tags))
                {
                    return list;
                }
                string[] parts = _tags.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string p in parts)
                {
                    string t = p.Trim();
                    if (!string.IsNullOrEmpty(t) && seen.Add(t))
                    {
                        list.Add(t);
                        if (list.Count >= 40)
                        {
                            break;
                        }
                    }
                }
                return list;
            }
        }

        public ObservableCollection<PostMetaChip> MetaChips
        {
            get { return _metaChips; }
            set { SetField(ref _metaChips, value); }
        }

        public PostItem()
        {
            _owner = "unknown";
            _tags = string.Empty;
            _previewUrl = string.Empty;
            _fileUrl = string.Empty;
            _localPath = string.Empty;
            _rating = "general";
            _statusText = "Готово";
            _createdAtText = DateTime.UtcNow.ToString("yyyy-MM-dd");
            _matchHint = string.Empty;
            _pinnedUtc = string.Empty;
            _metaChips = new ObservableCollection<PostMetaChip>();
        }

        public void RebuildMetaChips(IEnumerable<CardFieldConfig> configs)
        {
            ObservableCollection<PostMetaChip> next = new ObservableCollection<PostMetaChip>();
            if (configs != null)
            {
                foreach (CardFieldConfig cfg in configs)
                {
                    if (cfg == null || !cfg.IsEnabled)
                    {
                        continue;
                    }
                    string val = ResolveFieldValue(cfg);
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        next.Add(new PostMetaChip(cfg.Label, val));
                    }
                }
            }
            MetaChips = next;
        }

        private string ResolveFieldValue(CardFieldConfig cfg)
        {
            switch (cfg.FieldKey)
            {
                case CardFieldKey.Owner:
                    return string.IsNullOrWhiteSpace(Owner) ? "—" : Owner;
                case CardFieldKey.Score:
                    return Score.ToString();
                case CardFieldKey.Resolution:
                    return ResolutionText;
                case CardFieldKey.Rating:
                    return string.IsNullOrWhiteSpace(Rating) ? "general" : Rating;
                case CardFieldKey.FileSize:
                    if (FileSizeBytes <= 0)
                    {
                        return "—";
                    }
                    return (FileSizeBytes / (1024.0 * 1024.0)).ToString("0.0") + " МБ";
                case CardFieldKey.CreatedAt:
                    return string.IsNullOrWhiteSpace(CreatedAtText) ? "—" : CreatedAtText;
                case CardFieldKey.Tags:
                    if (string.IsNullOrWhiteSpace(Tags))
                    {
                        return "—";
                    }
                    string trimmed = Tags.Trim();
                    return trimmed.Length > 28 ? trimmed.Substring(0, 28) + "…" : trimmed;
                case CardFieldKey.Custom:
                default:
                    return cfg.CustomValue;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(storage, value))
            {
                return false;
            }
            storage = value;
            RaisePropertyChanged(propertyName);
            return true;
        }

        protected void RaisePropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }
}
