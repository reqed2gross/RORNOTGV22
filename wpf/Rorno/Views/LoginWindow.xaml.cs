using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Rorno.Models;
using Rorno.Services;

namespace Rorno.Views
{
    public partial class LoginWindow : Window
    {
        private readonly JsonSettingsService _settingsService;
        private readonly AppSettings _settings;

        public LoginWindow(JsonSettingsService settingsService, AppSettings settings)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _settings = settings ?? new AppSettings();

            LoginBox.Text = _settings.LastUserLogin ?? string.Empty;
            RememberCheck.IsChecked = _settings.RememberSession;

            Loaded += LoginWindow_Loaded;
            PreviewKeyDown += LoginWindow_PreviewKeyDown;
        }

        private void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoginBox.Focus();

            DoubleAnimation fadeIn = new DoubleAnimation
            {
                From = 0.0,
                To = 1.0,
                Duration = TimeSpan.FromMilliseconds(420),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            DoubleAnimation slideUp = new DoubleAnimation
            {
                From = 12.0,
                To = 0.0,
                Duration = TimeSpan.FromMilliseconds(420),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            RootContent.BeginAnimation(OpacityProperty, fadeIn);
            RootShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, slideUp);
        }

        private void LoginWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                DialogResult = false;
                Close();
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void PinBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Login_Click(sender, e);
            }
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            string login = (LoginBox.Text ?? string.Empty).Trim();
            string pin = PinBox.Password ?? string.Empty;

            if (string.IsNullOrWhiteSpace(login))
            {
                ShowError("Введите имя пользователя.");
                return;
            }

            if (string.IsNullOrWhiteSpace(pin) || pin.Length < 4)
            {
                ShowError("PIN-код должен содержать минимум 4 символа.");
                return;
            }

            string pinHash = JsonSettingsService.ComputePinHash(pin);
            if (!string.IsNullOrWhiteSpace(_settings.PinHash) &&
                !string.Equals(_settings.PinHash, pinHash, StringComparison.Ordinal))
            {
                ShowError("Неверный PIN-код для сохранённого профиля.");
                return;
            }

            _settings.LastUserLogin = login;
            _settings.PinHash = pinHash;
            _settings.RememberSession = RememberCheck.IsChecked == true;
            _settingsService.Save(_settings);

            DialogResult = true;
            Close();
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
