using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using Rorno.Models;

namespace Rorno.Services
{
    /// <summary>
    /// Concrete GDI+-friendly color palette shared by the WinForms tray ContextMenuStrip
    /// renderer so tray colors always match the active WPF theme.
    /// </summary>
    public sealed class TrayThemePalette
    {
        public bool IsLight { get; set; }
        public System.Drawing.Color Background { get; set; }
        public System.Drawing.Color Surface { get; set; }
        public System.Drawing.Color HoverBackground { get; set; }
        public System.Drawing.Color Border { get; set; }
        public System.Drawing.Color Separator { get; set; }
        public System.Drawing.Color TextPrimary { get; set; }
        public System.Drawing.Color TextMuted { get; set; }
        public System.Drawing.Color Accent { get; set; }
        public System.Drawing.Color AccentText { get; set; }
    }

    public static class ThemeService
    {
        private static readonly Uri BaseDictionaryUri = new Uri("pack://application:,,,/Rorno;component/Themes/DarkBase.xaml", UriKind.Absolute);

        public static bool IsPerformanceModeEnabled { get; private set; }
        public static AppTheme CurrentTheme { get; private set; }

        /// <summary>
        /// Raised whenever ApplyTheme switches the active WPF theme dictionary.
        /// Subscribers (e.g. MainWindow / TrayIconService) MUST unsubscribe on Dispose/Close.
        /// </summary>
        public static event EventHandler<AppTheme> ThemeChanged;

        static ThemeService()
        {
            CurrentTheme = AppTheme.Oled;
            IsPerformanceModeEnabled = false;
        }

        public static void ApplyTheme(AppTheme theme)
        {
            Application app = Application.Current;
            if (app == null)
            {
                return;
            }

            CurrentTheme = theme;
            Uri themeUri = GetThemeUri(theme);

            Collection<ResourceDictionary> merged = app.Resources.MergedDictionaries;
            ResourceDictionary nextTheme = new ResourceDictionary { Source = themeUri };
            ResourceDictionary baseDict = new ResourceDictionary { Source = BaseDictionaryUri };

            merged.Clear();
            merged.Add(nextTheme);
            merged.Add(baseDict);

            EventHandler<AppTheme> handler = ThemeChanged;
            if (handler != null)
            {
                handler(null, theme);
            }
        }

        public static TrayThemePalette GetTrayPalette(AppTheme theme)
        {
            switch (theme)
            {
                case AppTheme.Graphite:
                    return new TrayThemePalette
                    {
                        IsLight = false,
                        Background = System.Drawing.Color.FromArgb(24, 26, 32),      // #181A20
                        Surface = System.Drawing.Color.FromArgb(28, 30, 36),         // #1C1E24
                        HoverBackground = System.Drawing.Color.FromArgb(38, 42, 52), // #262A34
                        Border = System.Drawing.Color.FromArgb(43, 47, 58),          // #2B2F3A
                        Separator = System.Drawing.Color.FromArgb(43, 47, 58),
                        TextPrimary = System.Drawing.Color.FromArgb(230, 232, 236),  // #E6E8EC
                        TextMuted = System.Drawing.Color.FromArgb(117, 125, 140),    // #757D8C
                        Accent = System.Drawing.Color.FromArgb(100, 136, 234),       // #6488EA
                        AccentText = System.Drawing.Color.FromArgb(255, 255, 255)
                    };
                case AppTheme.Paper:
                    return new TrayThemePalette
                    {
                        IsLight = true,
                        Background = System.Drawing.Color.FromArgb(255, 255, 255),   // #FFFFFF
                        Surface = System.Drawing.Color.FromArgb(248, 247, 244),      // #F8F7F4
                        HoverBackground = System.Drawing.Color.FromArgb(232, 228, 220), // #E8E4DC
                        Border = System.Drawing.Color.FromArgb(223, 220, 213),       // #DFDCD5
                        Separator = System.Drawing.Color.FromArgb(223, 220, 213),
                        TextPrimary = System.Drawing.Color.FromArgb(24, 24, 27),     // #18181B
                        TextMuted = System.Drawing.Color.FromArgb(113, 113, 122),    // #71717A
                        Accent = System.Drawing.Color.FromArgb(24, 24, 27),          // #18181B
                        AccentText = System.Drawing.Color.FromArgb(255, 255, 255)
                    };
                case AppTheme.Nordic:
                    return new TrayThemePalette
                    {
                        IsLight = false,
                        Background = System.Drawing.Color.FromArgb(31, 38, 51),      // #1F2633
                        Surface = System.Drawing.Color.FromArgb(36, 43, 56),         // #242B38
                        HoverBackground = System.Drawing.Color.FromArgb(47, 57, 74), // #2F394A
                        Border = System.Drawing.Color.FromArgb(52, 63, 82),          // #343F52
                        Separator = System.Drawing.Color.FromArgb(52, 63, 82),
                        TextPrimary = System.Drawing.Color.FromArgb(236, 239, 244),  // #ECEFF4
                        TextMuted = System.Drawing.Color.FromArgb(129, 142, 163),    // #818EA3
                        Accent = System.Drawing.Color.FromArgb(136, 192, 208),       // #88C0D0
                        AccentText = System.Drawing.Color.FromArgb(17, 22, 31)
                    };
                case AppTheme.Frosted:
                    return new TrayThemePalette
                    {
                        IsLight = false,
                        Background = System.Drawing.Color.FromArgb(22, 27, 38),      // #161B26
                        Surface = System.Drawing.Color.FromArgb(34, 41, 56),         // #222938
                        HoverBackground = System.Drawing.Color.FromArgb(46, 56, 77), // #2E384D
                        Border = System.Drawing.Color.FromArgb(59, 71, 95),          // #3B475F
                        Separator = System.Drawing.Color.FromArgb(59, 71, 95),
                        TextPrimary = System.Drawing.Color.FromArgb(241, 245, 249),  // #F1F5F9
                        TextMuted = System.Drawing.Color.FromArgb(130, 145, 168),    // #8291A8
                        Accent = System.Drawing.Color.FromArgb(94, 168, 255),        // #5EA8FF
                        AccentText = System.Drawing.Color.FromArgb(11, 17, 28)
                    };
                case AppTheme.Monochrome:
                    return new TrayThemePalette
                    {
                        IsLight = false,
                        Background = System.Drawing.Color.FromArgb(17, 17, 17),      // #111111
                        Surface = System.Drawing.Color.FromArgb(22, 22, 22),         // #161616
                        HoverBackground = System.Drawing.Color.FromArgb(34, 34, 34), // #222222
                        Border = System.Drawing.Color.FromArgb(42, 42, 42),          // #2A2A2A
                        Separator = System.Drawing.Color.FromArgb(42, 42, 42),
                        TextPrimary = System.Drawing.Color.FromArgb(255, 255, 255),  // #FFFFFF
                        TextMuted = System.Drawing.Color.FromArgb(122, 122, 122),    // #7A7A7A
                        Accent = System.Drawing.Color.FromArgb(255, 255, 255),       // #FFFFFF
                        AccentText = System.Drawing.Color.FromArgb(13, 13, 13)
                    };
                case AppTheme.Oled:
                default:
                    return new TrayThemePalette
                    {
                        IsLight = false,
                        Background = System.Drawing.Color.FromArgb(14, 14, 18),      // #0E0E12
                        Surface = System.Drawing.Color.FromArgb(18, 18, 22),         // #121216
                        HoverBackground = System.Drawing.Color.FromArgb(28, 29, 36), // #1C1D24
                        Border = System.Drawing.Color.FromArgb(31, 32, 38),          // #1F2026
                        Separator = System.Drawing.Color.FromArgb(38, 39, 48),
                        TextPrimary = System.Drawing.Color.FromArgb(244, 244, 246),  // #F4F4F6
                        TextMuted = System.Drawing.Color.FromArgb(113, 113, 122),    // #71717A
                        Accent = System.Drawing.Color.FromArgb(255, 107, 0),         // #FF6B00
                        AccentText = System.Drawing.Color.FromArgb(10, 10, 12)
                    };
            }
        }

        public static void ApplyFont(string fontFamilyName)
        {
            Application app = Application.Current;
            if (app == null)
            {
                return;
            }
            string safeName = string.IsNullOrWhiteSpace(fontFamilyName) ? "Segoe UI" : fontFamilyName.Trim();
            app.Resources["AppFontFamily"] = new FontFamily(safeName);
        }

        public static void ApplyCornerRadius(double radius)
        {
            Application app = Application.Current;
            if (app == null)
            {
                return;
            }
            double clamped = Math.Max(0.0, Math.Min(20.0, radius));
            double inner = Math.Max(0.0, clamped - 3.0);
            app.Resources["AppCornerRadius"] = new CornerRadius(clamped);
            app.Resources["AppInnerCornerRadius"] = new CornerRadius(inner);
        }

        public static void ApplyPerformanceMode(bool enabled)
        {
            IsPerformanceModeEnabled = enabled;
            Application app = Application.Current;
            if (app == null)
            {
                return;
            }
            app.Resources["AppShadowsOpacity"] = enabled ? 0.0 : 0.35;
        }

        public static void ApplyTabAccent(string hexOrNull)
        {
            Application app = Application.Current;
            if (app == null)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(hexOrNull))
            {
                app.Resources.Remove("AccentColor");
                app.Resources.Remove("AccentHover");
                app.Resources.Remove("AccentBrush");
                return;
            }
            try
            {
                Color accent = (Color)ColorConverter.ConvertFromString(hexOrNull);
                SolidColorBrush brush = new SolidColorBrush(accent);
                brush.Freeze();

                Color hoverColor = Color.FromArgb(
                    accent.A,
                    (byte)Math.Min(255, accent.R + 24),
                    (byte)Math.Min(255, accent.G + 24),
                    (byte)Math.Min(255, accent.B + 24));
                SolidColorBrush hoverBrush = new SolidColorBrush(hoverColor);
                hoverBrush.Freeze();

                app.Resources["AccentBrush"] = brush;
                app.Resources["AccentColor"] = brush;
                app.Resources["AccentHover"] = hoverBrush;
            }
            catch (Exception)
            {
            }
        }

        public static Uri GetThemeUri(AppTheme theme)
        {
            string fileName;
            switch (theme)
            {
                case AppTheme.Graphite:
                    fileName = "Graphite.xaml";
                    break;
                case AppTheme.Paper:
                    fileName = "Paper.xaml";
                    break;
                case AppTheme.Nordic:
                    fileName = "Nordic.xaml";
                    break;
                case AppTheme.Frosted:
                    fileName = "Frosted.xaml";
                    break;
                case AppTheme.Monochrome:
                    fileName = "Monochrome.xaml";
                    break;
                case AppTheme.Oled:
                default:
                    fileName = "Oled.xaml";
                    break;
            }
            return new Uri("pack://application:,,,/Rorno;component/Themes/" + fileName, UriKind.Absolute);
        }
    }
}
