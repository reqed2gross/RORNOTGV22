using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using Rorno.Models;

namespace Rorno.Services
{
    public enum TrayBadgeState
    {
        Idle,
        Downloading,
        Error
    }

    public sealed class TrayIconCallbacks
    {
        public Action OpenMainWindow { get; set; }
        public Action ToggleWindowVisibility { get; set; }
        public Action OpenRandomFavorite { get; set; }
        public Action OpenLibrary { get; set; }
        public Action OpenFavorites { get; set; }
        public Action OpenDownloadsFolder { get; set; }
        public Action TogglePauseAllDownloads { get; set; }
        public Action LockWindow { get; set; }
        public Action ToggleDisguiseMode { get; set; }
        public Action ClearSearchHistory { get; set; }
        public Action OpenSettings { get; set; }
        public Action ExitApplication { get; set; }
    }

    /// <summary>
    /// ProfessionalColorTable mapped to Rorno's active TrayThemePalette so the WinForms
    /// ContextMenuStrip renders zero default white Windows chrome.
    /// </summary>
    internal sealed class ThemedTrayColorTable : ProfessionalColorTable
    {
        private readonly TrayThemePalette _palette;

        public ThemedTrayColorTable(TrayThemePalette palette)
        {
            _palette = palette;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground { get { return _palette.Background; } }
        public override Color ImageMarginGradientBegin { get { return _palette.Background; } }
        public override Color ImageMarginGradientMiddle { get { return _palette.Background; } }
        public override Color ImageMarginGradientEnd { get { return _palette.Background; } }
        public override Color MenuBorder { get { return _palette.Border; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return _palette.HoverBackground; } }
        public override Color MenuItemSelectedGradientBegin { get { return _palette.HoverBackground; } }
        public override Color MenuItemSelectedGradientEnd { get { return _palette.HoverBackground; } }
        public override Color MenuItemPressedGradientBegin { get { return _palette.HoverBackground; } }
        public override Color MenuItemPressedGradientEnd { get { return _palette.HoverBackground; } }
        public override Color SeparatorDark { get { return _palette.Separator; } }
        public override Color SeparatorLight { get { return Color.Transparent; } }
        public override Color CheckBackground { get { return _palette.Accent; } }
        public override Color CheckSelectedBackground { get { return _palette.Accent; } }
        public override Color CheckPressedBackground { get { return _palette.Accent; } }
    }

    /// <summary>
    /// Custom ToolStripProfessionalRenderer drawing themed background, rounded hover fill,
    /// muted disabled text, crisp 1px separators, and an explicit checkbox/checkmark
    /// for checkable items such as "Режим маскировки".
    /// Holds only value-type Color references — disposes cleanly with zero GDI+ leaks.
    /// </summary>
    internal sealed class ThemedTrayMenuRenderer : ToolStripProfessionalRenderer, IDisposable
    {
        private TrayThemePalette _palette;
        private bool _disposed;

        public ThemedTrayMenuRenderer(TrayThemePalette palette)
            : base(new ThemedTrayColorTable(palette))
        {
            _palette = palette;
            RoundedEdges = false;
        }

        public TrayThemePalette Palette
        {
            get { return _palette; }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(_palette.Background))
            {
                e.Graphics.FillRectangle(bg, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle rect = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen borderPen = new Pen(_palette.Border, 1f))
            {
                e.Graphics.DrawRectangle(borderPen, rect);
            }
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush marginBg = new SolidBrush(_palette.Background))
            {
                e.Graphics.FillRectangle(marginBg, e.AffectedBounds);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                return;
            }
            if (!e.Item.Selected && !e.Item.Pressed)
            {
                return;
            }

            Rectangle rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = CreateRoundedRect(rect, 5))
            using (SolidBrush fill = new SolidBrush(_palette.HoverBackground))
            {
                e.Graphics.FillPath(fill, path);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen sepPen = new Pen(_palette.Separator, 1f))
            {
                e.Graphics.DrawLine(sepPen, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = _palette.TextMuted;
            }
            else if (e.Item.Selected)
            {
                e.TextColor = _palette.TextPrimary;
            }
            else
            {
                e.TextColor = _palette.TextPrimary;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            bool isChecked = item != null && item.Checked;
            DrawCheckBox(e.Graphics, e.ImageRectangle, isChecked);
        }

        public void DrawCheckBox(Graphics g, Rectangle bounds, bool isChecked)
        {
            int size = 14;
            int x = bounds.X + Math.Max(0, (bounds.Width - size) / 2);
            int y = bounds.Y + Math.Max(0, (bounds.Height - size) / 2);
            Rectangle box = new Rectangle(x, y, size, size);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = CreateRoundedRect(box, 3))
            {
                if (isChecked)
                {
                    using (SolidBrush fill = new SolidBrush(_palette.Accent))
                    {
                        g.FillPath(fill, path);
                    }
                    using (Pen checkPen = new Pen(_palette.AccentText, 2f))
                    {
                        checkPen.StartCap = LineCap.Round;
                        checkPen.EndCap = LineCap.Round;
                        checkPen.LineJoin = LineJoin.Round;
                        g.DrawLines(checkPen, new PointF[]
                        {
                            new PointF(x + 3.2f, y + 7.2f),
                            new PointF(x + 6.0f, y + 10.2f),
                            new PointF(x + 11.0f, y + 4.0f)
                        });
                    }
                }
                else
                {
                    using (SolidBrush emptyFill = new SolidBrush(_palette.Surface))
                    using (Pen borderPen = new Pen(_palette.TextMuted, 1.2f))
                    {
                        g.FillPath(emptyFill, path);
                        g.DrawPath(borderPen, path);
                    }
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _palette = null;
        }
    }

    /// <summary>
    /// System tray integration built on System.Windows.Forms.NotifyIcon with full theme
    /// synchronization (Oled, Graphite, Paper, Nordic, Frosted, Monochrome), taskbar-adaptive
    /// icon contrast (16/20/24/32), custom checkmark rendering, and strict leak-free disposal.
    /// </summary>
    public sealed class TrayIconService : IDisposable
    {
        private const int SM_CXSMICON = 49;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private readonly AppSettings _settings;
        private readonly TrayIconCallbacks _callbacks;
        private NotifyIcon _notifyIcon;
        private ContextMenuStrip _menu;
        private ThemedTrayMenuRenderer _renderer;
        private Font _menuFont;
        private Font _menuBoldFont;

        private ToolStripMenuItem _itemOpen;
        private ToolStripMenuItem _itemRandomFavorite;
        private ToolStripMenuItem _itemLibrary;
        private ToolStripMenuItem _itemFavorites;
        private ToolStripMenuItem _itemOpenDownloads;
        private ToolStripMenuItem _itemDownloadsStatus;
        private ToolStripMenuItem _itemPauseDownloads;
        private ToolStripMenuItem _itemLockWindow;
        private ToolStripMenuItem _itemDisguiseMode;
        private ToolStripMenuItem _itemClearSearchHistory;
        private ToolStripMenuItem _itemSettings;
        private ToolStripMenuItem _itemExit;

        private Icon _iconIdle;
        private Icon _iconDownloading;
        private Icon _iconError;
        private Icon _iconDisguise;

        private TrayBadgeState _badgeState = TrayBadgeState.Idle;
        private AppTheme _currentTheme;
        private int _iconSize;
        private bool _isDisguiseMode;
        private bool _isIconVisible = true;
        private bool _disposed;

        public bool IsIconVisible
        {
            get { return _isIconVisible; }
        }

        public TrayIconService(AppSettings settings, TrayIconCallbacks callbacks)
        {
            _settings = settings;
            _callbacks = callbacks ?? new TrayIconCallbacks();
            _isDisguiseMode = settings != null && settings.DisguiseModeEnabled;
            _currentTheme = settings != null ? settings.Theme : ThemeService.CurrentTheme;
            _iconSize = ResolveOptimalTrayIconSize();

            LoadIcons(IsTaskbarLightTheme());
            BuildContextMenu();
            ApplyTheme(_currentTheme);
            BuildNotifyIcon();
            ApplyVisualState();
            UpdateLiveStatus(0, "0.0 МБ/с", false, 0, 0, false);
        }

        /// <summary>
        /// Updates the tray ContextMenuStrip renderer palette and refreshes icon contrast
        /// whenever the app switches between Oled, Graphite, Paper, Nordic, Frosted, or Monochrome.
        /// </summary>
        public void ApplyTheme(AppTheme theme)
        {
            if (_disposed || _menu == null)
            {
                return;
            }

            _currentTheme = theme;
            TrayThemePalette palette = ThemeService.GetTrayPalette(theme);

            ThemedTrayMenuRenderer previousRenderer = _renderer;
            ThemedTrayMenuRenderer nextRenderer = new ThemedTrayMenuRenderer(palette);
            _menu.Renderer = nextRenderer;
            _menu.BackColor = palette.Background;
            _menu.ForeColor = palette.TextPrimary;
            _renderer = nextRenderer;

            if (previousRenderer != null)
            {
                previousRenderer.Dispose();
            }

            for (int i = 0; i < _menu.Items.Count; i++)
            {
                ToolStripItem item = _menu.Items[i];
                item.BackColor = palette.Background;
                item.ForeColor = item.Enabled ? palette.TextPrimary : palette.TextMuted;
            }

            // Refresh icon outline contrast for light taskbars / Paper theme
            bool useLightContrast = IsTaskbarLightTheme() || palette.IsLight;
            ReloadIcons(useLightContrast);
            ApplyVisualState();

            _menu.Invalidate(true);
        }

        private static int ResolveOptimalTrayIconSize()
        {
            int metric = GetSystemMetrics(SM_CXSMICON);
            if (metric >= 32) return 32;
            if (metric >= 24) return 24;
            if (metric >= 20) return 20;
            return 16;
        }

        private static bool IsTaskbarLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme");
                        if (val is int)
                        {
                            return ((int)val) == 1;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private void LoadIcons(bool lightTaskbarOutline)
        {
            Icon rawBase = LoadRornoIconFromDiskOrResource(_iconSize);
            Icon baseWithRim = CreateTaskbarSafeIcon(rawBase, _iconSize, lightTaskbarOutline, Color.Empty);
            Icon downloading = CreateTaskbarSafeIcon(rawBase, _iconSize, lightTaskbarOutline, Color.FromArgb(46, 204, 113));
            Icon error = CreateTaskbarSafeIcon(rawBase, _iconSize, lightTaskbarOutline, Color.FromArgb(231, 76, 60));
            rawBase.Dispose();

            _iconIdle = baseWithRim;
            _iconDownloading = downloading;
            _iconError = error;
            _iconDisguise = CreateDisguiseUtilityIcon(_iconSize, lightTaskbarOutline);
        }

        private void ReloadIcons(bool lightTaskbarOutline)
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Icon = null;
            }
            DisposeIcon(ref _iconIdle);
            DisposeIcon(ref _iconDownloading);
            DisposeIcon(ref _iconError);
            DisposeIcon(ref _iconDisguise);
            LoadIcons(lightTaskbarOutline);
        }

        private static Icon LoadRornoIconFromDiskOrResource(int size)
        {
            try
            {
                string diskPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "rorno.ico");
                if (File.Exists(diskPath))
                {
                    return new Icon(diskPath, new Size(size, size));
                }
            }
            catch
            {
            }

            try
            {
                Uri packUri = new Uri("pack://application:,,,/Resources/rorno.ico", UriKind.Absolute);
                System.Windows.Resources.StreamResourceInfo info = System.Windows.Application.GetResourceStream(packUri);
                if (info != null && info.Stream != null)
                {
                    using (info.Stream)
                    {
                        return new Icon(info.Stream, new Size(size, size));
                    }
                }
            }
            catch
            {
            }

            return (Icon)SystemIcons.Application.Clone();
        }

        private static Icon CreateTaskbarSafeIcon(Icon baseIcon, int size, bool lightTaskbarOutline, Color badgeColor)
        {
            if (baseIcon == null)
            {
                return (Icon)SystemIcons.Application.Clone();
            }

            using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.DrawIcon(baseIcon, new Rectangle(0, 0, size, size));

                // Subtle contrasting rim so the dark "R" emblem stays crisp on both light and dark taskbars
                Color rimColor = lightTaskbarOutline
                    ? Color.FromArgb(200, 24, 24, 27)
                    : Color.FromArgb(140, 255, 160, 80);
                using (Pen rim = new Pen(rimColor, 1f))
                {
                    int radius = Math.Max(2, size / 5);
                    using (GraphicsPath border = CreateRoundedPath(new Rectangle(0, 0, size - 1, size - 1), radius))
                    {
                        g.DrawPath(rim, border);
                    }
                }

                if (!badgeColor.IsEmpty)
                {
                    int dotSize = Math.Max(6, size / 3);
                    int ringSize = dotSize + 2;
                    int rx = size - ringSize;
                    int ry = size - ringSize;
                    Color ringColor = lightTaskbarOutline ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(245, 12, 12, 16);
                    using (SolidBrush ringBrush = new SolidBrush(ringColor))
                    using (SolidBrush dotBrush = new SolidBrush(badgeColor))
                    {
                        g.FillEllipse(ringBrush, rx, ry, ringSize, ringSize);
                        g.FillEllipse(dotBrush, rx + 1, ry + 1, dotSize, dotSize);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Icon CreateDisguiseUtilityIcon(int size, bool lightTaskbarOutline)
        {
            using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(240, 74, 85, 98)))
            using (Pen border = new Pen(lightTaskbarOutline ? Color.FromArgb(255, 45, 55, 72) : Color.FromArgb(255, 180, 190, 202), 1.2f))
            using (Pen pulse = new Pen(Color.FromArgb(255, 236, 240, 245), Math.Max(1.4f, size / 14f)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.FillEllipse(bg, 1, 1, size - 3, size - 3);
                g.DrawEllipse(border, 1, 1, size - 3, size - 3);

                pulse.StartCap = LineCap.Round;
                pulse.EndCap = LineCap.Round;
                pulse.LineJoin = LineJoin.Round;
                float s = size;
                PointF[] wave = new PointF[]
                {
                    new PointF(s * 0.22f, s * 0.53f),
                    new PointF(s * 0.38f, s * 0.53f),
                    new PointF(s * 0.46f, s * 0.31f),
                    new PointF(s * 0.55f, s * 0.69f),
                    new PointF(s * 0.63f, s * 0.53f),
                    new PointF(s * 0.78f, s * 0.53f)
                };
                g.DrawLines(pulse, wave);

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private void BuildContextMenu()
        {
            _menuFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _menuBoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            _menu = new ContextMenuStrip
            {
                ShowImageMargin = true,
                ShowCheckMargin = true,
                Font = _menuFont,
                Padding = new Padding(2, 6, 2, 6)
            };

            _itemOpen = CreateItem(_isDisguiseMode ? "Открыть монитор" : "Открыть Rorno", _menuBoldFont);
            _itemOpen.Click += delegate { InvokeCallback(_callbacks.OpenMainWindow); };

            _itemRandomFavorite = CreateItem("Случайный пост из избранного", _menuFont);
            _itemRandomFavorite.Click += delegate { InvokeCallback(_callbacks.OpenRandomFavorite); };

            _itemLibrary = CreateItem("Библиотека", _menuFont);
            _itemLibrary.Click += delegate { InvokeCallback(_callbacks.OpenLibrary); };

            _itemFavorites = CreateItem("Избранное", _menuFont);
            _itemFavorites.Click += delegate { InvokeCallback(_callbacks.OpenFavorites); };

            _itemOpenDownloads = CreateItem("Открыть папку загрузок", _menuFont);
            _itemOpenDownloads.Click += delegate { InvokeCallback(_callbacks.OpenDownloadsFolder); };

            _itemDownloadsStatus = CreateItem("Загрузки: 0 активных (0.0 МБ/с)", _menuFont);
            _itemDownloadsStatus.Enabled = false;

            _itemPauseDownloads = CreateItem("Пауза всех загрузок", _menuFont);
            _itemPauseDownloads.Click += delegate { InvokeCallback(_callbacks.TogglePauseAllDownloads); };

            _itemLockWindow = CreateItem("Заблокировать окно", _menuFont);
            _itemLockWindow.Click += delegate { InvokeCallback(_callbacks.LockWindow); };

            _itemDisguiseMode = CreateItem("Режим маскировки", _menuFont);
            _itemDisguiseMode.CheckOnClick = false;
            _itemDisguiseMode.Checked = _isDisguiseMode;
            _itemDisguiseMode.Paint += DisguiseItem_Paint;
            _itemDisguiseMode.Click += delegate { InvokeCallback(_callbacks.ToggleDisguiseMode); };

            _itemClearSearchHistory = CreateItem("Очистить историю поиска", _menuFont);
            _itemClearSearchHistory.Click += delegate { InvokeCallback(_callbacks.ClearSearchHistory); };

            _itemSettings = CreateItem("Настройки", _menuFont);
            _itemSettings.Click += delegate { InvokeCallback(_callbacks.OpenSettings); };

            _itemExit = CreateItem("Выход", _menuFont);
            _itemExit.Click += delegate { InvokeCallback(_callbacks.ExitApplication); };

            _menu.Items.Add(_itemOpen);
            _menu.Items.Add(_itemRandomFavorite);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_itemLibrary);
            _menu.Items.Add(_itemFavorites);
            _menu.Items.Add(_itemOpenDownloads);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_itemDownloadsStatus);
            _menu.Items.Add(_itemPauseDownloads);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_itemLockWindow);
            _menu.Items.Add(_itemDisguiseMode);
            _menu.Items.Add(_itemClearSearchHistory);
            _menu.Items.Add(_itemSettings);
            _menu.Items.Add(_itemExit);
        }

        private static ToolStripMenuItem CreateItem(string text, Font font)
        {
            return new ToolStripMenuItem(text)
            {
                Font = font,
                Padding = new Padding(4, 5, 14, 5)
            };
        }

        private void DisguiseItem_Paint(object sender, PaintEventArgs e)
        {
            // Always paint an explicit checkbox box even when unchecked so the toggle is unmistakable
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null || item.Checked || _renderer == null)
            {
                return;
            }
            Rectangle checkRect = new Rectangle(6, (item.Height - 16) / 2, 16, 16);
            _renderer.DrawCheckBox(e.Graphics, checkRect, false);
        }

        private void BuildNotifyIcon()
        {
            _notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = _menu,
                Visible = _isIconVisible
            };
            _notifyIcon.DoubleClick += NotifyIcon_DoubleClick;
        }

        private void NotifyIcon_DoubleClick(object sender, EventArgs e)
        {
            InvokeCallback(_callbacks.ToggleWindowVisibility);
        }

        public void SetDisguiseMode(bool enabled)
        {
            if (_disposed)
            {
                return;
            }
            _isDisguiseMode = enabled;
            if (_itemDisguiseMode != null)
            {
                _itemDisguiseMode.Checked = enabled;
            }
            if (_itemOpen != null)
            {
                _itemOpen.Text = enabled ? "Открыть монитор" : "Открыть Rorno";
            }
            ApplyVisualState();
            if (_menu != null)
            {
                _menu.Invalidate(true);
            }
        }

        public void SetTrayIconVisible(bool visible)
        {
            if (_disposed)
            {
                return;
            }
            _isIconVisible = visible;
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = visible;
            }
        }

        public void ToggleTrayIconVisibility()
        {
            SetTrayIconVisible(!_isIconVisible);
        }

        public void UpdateLiveStatus(
            int activeDownloads,
            string speedText,
            bool isPaused,
            long cacheBytes,
            long ramBytes,
            bool hasError)
        {
            if (_disposed)
            {
                return;
            }

            if (_itemDownloadsStatus != null)
            {
                string safeSpeed = string.IsNullOrWhiteSpace(speedText) ? "0.0 МБ/с" : speedText;
                _itemDownloadsStatus.Text = string.Format(
                    "Загрузки: {0} активных ({1})",
                    activeDownloads,
                    safeSpeed);
            }

            if (_itemPauseDownloads != null)
            {
                _itemPauseDownloads.Text = isPaused ? "Возобновить все загрузки" : "Пауза всех загрузок";
            }

            if (hasError)
            {
                _badgeState = TrayBadgeState.Error;
            }
            else if (activeDownloads > 0 && !isPaused)
            {
                _badgeState = TrayBadgeState.Downloading;
            }
            else
            {
                _badgeState = TrayBadgeState.Idle;
            }

            ApplyVisualState();

            string cacheText = MediaCacheService.FormatBytes(cacheBytes);
            string ramText = MediaCacheService.FormatBytes(ramBytes);
            string title = _isDisguiseMode ? "Системный монитор ресурсов" : "Rorno";
            string fullTooltip = _isDisguiseMode
                ? string.Format("{0}\nЗадачи: {1} ({2})\nКэш: {3} | RAM: {4}", title, activeDownloads, speedText, cacheText, ramText)
                : string.Format("{0}\nЗагрузки: {1} ({2})\nКэш: {3} | RAM: {4}", title, activeDownloads, speedText, cacheText, ramText);

            SetNotifyIconTextSafe(fullTooltip);
        }

        public void ShowBalloon(string title, string message, BackgroundNotificationLevel level, int timeoutMs = 4000)
        {
            if (_disposed || _notifyIcon == null || !_isIconVisible)
            {
                return;
            }
            if (_settings != null && !_settings.TrayBalloonNotifications)
            {
                return;
            }

            ToolTipIcon icon = ToolTipIcon.Info;
            if (level == BackgroundNotificationLevel.Warning)
            {
                icon = ToolTipIcon.Warning;
            }
            else if (level == BackgroundNotificationLevel.Error)
            {
                icon = ToolTipIcon.Error;
            }

            string effectiveTitle = _isDisguiseMode ? "Системное уведомление" : (title ?? "Rorno");
            try
            {
                _notifyIcon.ShowBalloonTip(timeoutMs, effectiveTitle, message ?? string.Empty, icon);
            }
            catch
            {
            }
        }

        private void ApplyVisualState()
        {
            if (_notifyIcon == null)
            {
                return;
            }

            if (_isDisguiseMode)
            {
                _notifyIcon.Icon = _iconDisguise;
                return;
            }

            switch (_badgeState)
            {
                case TrayBadgeState.Downloading:
                    _notifyIcon.Icon = _iconDownloading;
                    break;
                case TrayBadgeState.Error:
                    _notifyIcon.Icon = _iconError;
                    break;
                default:
                    _notifyIcon.Icon = _iconIdle;
                    break;
            }
        }

        private void SetNotifyIconTextSafe(string text)
        {
            if (_notifyIcon == null)
            {
                return;
            }

            string safe = text ?? "Rorno";
            if (safe.Length >= 128)
            {
                safe = safe.Substring(0, 127);
            }

            try
            {
                Type t = typeof(NotifyIcon);
                BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo textField = t.GetField("text", hidden);
                FieldInfo addedField = t.GetField("added", hidden);
                MethodInfo updateMethod = t.GetMethod("UpdateIcon", hidden);

                if (textField != null && addedField != null && updateMethod != null)
                {
                    textField.SetValue(_notifyIcon, safe);
                    if ((bool)addedField.GetValue(_notifyIcon))
                    {
                        updateMethod.Invoke(_notifyIcon, new object[] { true });
                    }
                    return;
                }
            }
            catch
            {
            }

            _notifyIcon.Text = safe.Length > 63 ? safe.Substring(0, 63) : safe;
        }

        private static void InvokeCallback(Action action)
        {
            if (action == null)
            {
                return;
            }
            System.Windows.Application app = System.Windows.Application.Current;
            if (app != null && app.Dispatcher != null && !app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_itemDisguiseMode != null)
            {
                _itemDisguiseMode.Paint -= DisguiseItem_Paint;
            }

            if (_notifyIcon != null)
            {
                _notifyIcon.DoubleClick -= NotifyIcon_DoubleClick;
                _notifyIcon.Visible = false;
                _notifyIcon.Icon = null;
                _notifyIcon.ContextMenuStrip = null;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }

            if (_menu != null)
            {
                _menu.Renderer = null;
                _menu.Dispose();
                _menu = null;
            }

            if (_renderer != null)
            {
                _renderer.Dispose();
                _renderer = null;
            }

            if (_menuFont != null)
            {
                _menuFont.Dispose();
                _menuFont = null;
            }
            if (_menuBoldFont != null)
            {
                _menuBoldFont.Dispose();
                _menuBoldFont = null;
            }

            DisposeIcon(ref _iconIdle);
            DisposeIcon(ref _iconDownloading);
            DisposeIcon(ref _iconError);
            DisposeIcon(ref _iconDisguise);
        }

        private static void DisposeIcon(ref Icon icon)
        {
            if (icon != null)
            {
                icon.Dispose();
                icon = null;
            }
        }
    }
}
