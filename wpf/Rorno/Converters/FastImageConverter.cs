using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.Converters
{
    public class FastImageConverter : IValueConverter
    {
        private const int MaxCacheEntries = 700;
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, BitmapImage> Cache = new Dictionary<string, BitmapImage>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> LruOrder = new LinkedList<string>();

        public static PreviewQualityMode QualityMode { get; set; }

        public static void ClearMemoryCache()
        {
            lock (CacheLock)
            {
                Cache.Clear();
                LruOrder.Clear();
            }
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string url = value as string;
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            string paramText = parameter as string;
            bool isFullRes = string.Equals(paramText, "full", StringComparison.OrdinalIgnoreCase);
            int decodeWidth = 340;
            int parsed;
            if (!isFullRes && !string.IsNullOrWhiteSpace(paramText) && int.TryParse(paramText, out parsed) && parsed >= 64)
            {
                decodeWidth = parsed;
            }
            if (!isFullRes)
            {
                if (QualityMode == PreviewQualityMode.Eco)
                {
                    if (decodeWidth > 240)
                    {
                        decodeWidth = 240;
                    }
                }
                else if (QualityMode == PreviewQualityMode.Sharp)
                {
                    if (decodeWidth < 640)
                    {
                        decodeWidth = 640;
                    }
                }
                else if (decodeWidth > 360)
                {
                    decodeWidth = 360;
                }
            }
            else
            {
                decodeWidth = 0;
            }

            string cacheKey = (isFullRes ? "full" : decodeWidth.ToString()) + "|" + url;
            lock (CacheLock)
            {
                BitmapImage cached;
                if (Cache.TryGetValue(cacheKey, out cached))
                {
                    return cached;
                }
            }

            Uri uri;
            bool isLocal = false;
            string diskPath = isFullRes ? string.Empty : MediaCacheService.GetImageCachePath(url, decodeWidth);
            if (File.Exists(url))
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                {
                    return null;
                }
                isLocal = true;
            }
            else if (!isFullRes && !string.IsNullOrEmpty(diskPath) && File.Exists(diskPath))
            {
                if (!Uri.TryCreate(diskPath, UriKind.Absolute, out uri))
                {
                    return null;
                }
                isLocal = true;
            }
            else
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                {
                    return null;
                }
                if (!isFullRes)
                {
                    // Warm disk cache asynchronously without blocking the UI thread
                    string captureUrl = url;
                    int captureWidth = decodeWidth;
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        MediaCacheService.CacheImageToDiskAsync(captureUrl, captureWidth, CancellationToken.None);
                    });
                }
            }

            try
            {
                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = uri;
                if (!isFullRes && decodeWidth > 0)
                {
                    bmp.DecodePixelWidth = decodeWidth;
                }
                bmp.CacheOption = isLocal ? BitmapCacheOption.OnLoad : BitmapCacheOption.OnDemand;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bmp.EndInit();

                if (bmp.CanFreeze)
                {
                    bmp.Freeze();
                }

                lock (CacheLock)
                {
                    if (!Cache.ContainsKey(cacheKey))
                    {
                        if (Cache.Count >= MaxCacheEntries && LruOrder.First != null)
                        {
                            string oldestKey = LruOrder.First.Value;
                            LruOrder.RemoveFirst();
                            Cache.Remove(oldestKey);
                        }
                        Cache[cacheKey] = bmp;
                        LruOrder.AddLast(cacheKey);
                    }
                }
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
