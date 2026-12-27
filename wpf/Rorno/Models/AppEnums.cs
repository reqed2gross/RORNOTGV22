namespace Rorno.Models
{
    public enum AppTheme
    {
        Oled,
        Graphite,
        Paper,
        Nordic,
        Frosted,
        Monochrome
    }

    public enum AnimationSpeed
    {
        Smooth = 350,
        Snappy = 120,
        Off = 0
    }

    public enum MediaTypeFilter
    {
        All,
        Photo,
        Video
    }

    public enum CardFieldKey
    {
        Owner,
        Score,
        Resolution,
        Rating,
        FileSize,
        CreatedAt,
        Tags,
        Custom
    }

    public enum HomeViewMode
    {
        Grid,
        Tiles,
        Compact,
        List
    }

    public enum SortMode
    {
        Newest,
        Popular,
        MostLiked,
        MostViewed
    }

    public enum MediaCategory
    {
        All,
        Photo,
        Video
    }

    public enum OrientationFilter
    {
        All,
        Landscape,
        Portrait,
        Square
    }

    public enum ResolutionFilter
    {
        All,
        HdPlus,
        Uhd4K
    }

    public enum SavedSortMode
    {
        Newest,
        SizeDesc,
        SizeAsc,
        RatingDesc
    }

    public enum PreviewQualityMode
    {
        Eco,
        Fast,
        Sharp
    }

    public enum VideoStreamQuality
    {
        P1080,
        P720,
        P480
    }

    public enum MaxPostSizeFilter
    {
        All,
        Under5Mb,
        Under15Mb,
        Under30Mb
    }
}
