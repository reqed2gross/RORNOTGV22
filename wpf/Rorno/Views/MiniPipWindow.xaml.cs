using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Rorno.Views
{
    public partial class MiniPipWindow : Window
    {
        private bool _isPlaying = true;
        private bool _isMuted;
        private double _startPositionSeconds;
        private Uri _pendingPipUri;

        public Action<double> OnClosedWithPosition;

        public MiniPipWindow(string mediaPath, string title, double startSeconds, double volume, bool isMuted)
        {
            InitializeComponent();
            _startPositionSeconds = startSeconds;
            _isMuted = isMuted;

            if (PipTitleText != null)
            {
                PipTitleText.Text = string.IsNullOrWhiteSpace(title) ? "Rorno PiP" : title;
            }

            // Place in bottom-right corner of the primary work area
            Rect work = SystemParameters.WorkArea;
            Left = Math.Max(work.Left, work.Right - Width - 22);
            Top = Math.Max(work.Top, work.Bottom - Height - 22);

            if (PipMedia != null)
            {
                PipMedia.Volume = Math.Max(0.0, Math.Min(1.0, volume));
                PipMedia.IsMuted = isMuted;
                UpdateMuteButton();
                if (!string.IsNullOrWhiteSpace(mediaPath))
                {
                    string resolved = mediaPath;
                    if (!File.Exists(resolved))
                    {
                        string cached = Services.MediaCacheService.GetLocalVideoPathIfCached(mediaPath);
                        if (!string.IsNullOrWhiteSpace(cached) && File.Exists(cached))
                        {
                            resolved = cached;
                        }
                    }
                    Uri uri;
                    if (Uri.TryCreate(resolved, UriKind.Absolute, out uri) &&
                        !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!uri.IsFile || File.Exists(uri.LocalPath))
                        {
                            _pendingPipUri = uri;
                        }
                    }
                }
            }

            Loaded += MiniPipWindow_Loaded;
            Closing += MiniPipWindow_Closing;
        }

        private void MiniPipWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_pendingPipUri == null || PipMedia == null)
            {
                return;
            }
            Uri uri = _pendingPipUri;
            _pendingPipUri = null;
            if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            try
            {
                PipMedia.Source = uri;
                PipMedia.Play();
                _isPlaying = true;
            }
            catch (Exception)
            {
                _isPlaying = false;
            }
        }

        private void PipMedia_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (_startPositionSeconds > 0.5 && PipMedia.NaturalDuration.HasTimeSpan)
            {
                double maxSec = Math.Max(0.0, PipMedia.NaturalDuration.TimeSpan.TotalSeconds - 0.5);
                PipMedia.Position = TimeSpan.FromSeconds(Math.Min(_startPositionSeconds, maxSec));
            }
        }

        private void PipMedia_MediaEnded(object sender, RoutedEventArgs e)
        {
            if (PipMedia != null && PipMedia.IsLoaded)
            {
                try
                {
                    PipMedia.Position = TimeSpan.Zero;
                    PipMedia.Play();
                }
                catch (Exception)
                {
                }
            }
        }

        private void PipRoot_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && (e.OriginalSource == sender || e.OriginalSource == PipMedia))
            {
                try
                {
                    DragMove();
                }
                catch (Exception)
                {
                }
            }
        }

        private void PipRoot_MouseEnter(object sender, MouseEventArgs e)
        {
            FadeHud(1.0);
        }

        private void PipRoot_MouseLeave(object sender, MouseEventArgs e)
        {
            FadeHud(0.0);
        }

        private void FadeHud(double target)
        {
            if (PipHud == null)
            {
                return;
            }
            DoubleAnimation anim = new DoubleAnimation
            {
                To = target,
                Duration = TimeSpan.FromMilliseconds(140)
            };
            PipHud.BeginAnimation(OpacityProperty, anim);
        }

        private void PipPlay_Click(object sender, RoutedEventArgs e)
        {
            if (PipMedia == null)
            {
                return;
            }
            if (_isPlaying)
            {
                PipMedia.Pause();
                _isPlaying = false;
                PipPlayBtn.Content = "▶";
            }
            else
            {
                PipMedia.Play();
                _isPlaying = true;
                PipPlayBtn.Content = "⏸";
            }
        }

        private void PipMute_Click(object sender, RoutedEventArgs e)
        {
            _isMuted = !_isMuted;
            if (PipMedia != null)
            {
                PipMedia.IsMuted = _isMuted;
            }
            UpdateMuteButton();
        }

        private void UpdateMuteButton()
        {
            if (PipMuteBtn != null)
            {
                PipMuteBtn.Content = _isMuted ? "🔇" : "♪";
            }
        }

        private void PipClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void MiniPipWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            double pos = 0.0;
            try
            {
                if (PipMedia != null)
                {
                    pos = PipMedia.Position.TotalSeconds;
                    PipMedia.Stop();
                    PipMedia.Close();
                    PipMedia.Source = null;
                }
            }
            catch (Exception)
            {
            }
            Action<double> handler = OnClosedWithPosition;
            if (handler != null)
            {
                handler(pos);
            }
        }
    }
}
