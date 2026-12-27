using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using Rorno.Models;

namespace Rorno.Services
{
    /// <summary>
    /// Handles secure PIN/password storage (salted PBKDF2-SHA256 protected via DPAPI),
    /// lock/unlock state, and auto-lock on Windows session lock (Win+L) or sleep/suspend.
    /// </summary>
    public sealed class PrivacyLockService : IDisposable
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 100000;
        private const string V2Prefix = "dpapi-pbkdf2:";

        private readonly AppSettings _settings;
        private bool _isLocked;
        private bool _subscribed;
        private bool _disposed;

        public event EventHandler LockStateChanged;
        public event EventHandler AutoLockRequested;

        public bool IsLocked
        {
            get { return _isLocked; }
        }

        public bool HasPinConfigured
        {
            get { return _settings != null && !string.IsNullOrWhiteSpace(_settings.PinHash); }
        }

        public PrivacyLockService(AppSettings settings)
        {
            _settings = settings;
            SubscribeSystemEvents();
        }

        public void Lock()
        {
            if (_isLocked)
            {
                return;
            }
            _isLocked = true;
            RaiseLockStateChanged();
        }

        public bool TryUnlock(string pinOrPassword)
        {
            if (!_isLocked)
            {
                return true;
            }

            if (!HasPinConfigured)
            {
                _isLocked = false;
                RaiseLockStateChanged();
                return true;
            }

            if (VerifyPin(pinOrPassword, _settings.PinHash))
            {
                _isLocked = false;
                RaiseLockStateChanged();
                return true;
            }

            return false;
        }

        public static string CreateProtectedPinHash(string pinOrPassword)
        {
            if (string.IsNullOrEmpty(pinOrPassword))
            {
                return string.Empty;
            }

            byte[] salt = new byte[SaltSize];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
            }

            byte[] derived = DerivePbkdf2(pinOrPassword, salt, Iterations, HashSize);
            byte[] payload = new byte[4 + SaltSize + HashSize];
            byte[] iterBytes = BitConverter.GetBytes(Iterations);
            Buffer.BlockCopy(iterBytes, 0, payload, 0, 4);
            Buffer.BlockCopy(salt, 0, payload, 4, SaltSize);
            Buffer.BlockCopy(derived, 0, payload, 4 + SaltSize, HashSize);

            string rawBase64 = Convert.ToBase64String(payload);
            return V2Prefix + JsonSettingsService.ProtectSecret(rawBase64);
        }

        public static bool VerifyPin(string input, string storedHash)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrWhiteSpace(storedHash))
            {
                return false;
            }

            if (storedHash.StartsWith(V2Prefix, StringComparison.Ordinal))
            {
                string protectedPart = storedHash.Substring(V2Prefix.Length);
                string unprotected = JsonSettingsService.UnprotectSecret(protectedPart);
                if (string.IsNullOrEmpty(unprotected))
                {
                    return false;
                }

                try
                {
                    byte[] payload = Convert.FromBase64String(unprotected);
                    if (payload.Length != 4 + SaltSize + HashSize)
                    {
                        return false;
                    }

                    int iterations = BitConverter.ToInt32(payload, 0);
                    if (iterations < 10000 || iterations > 2000000)
                    {
                        return false;
                    }

                    byte[] salt = new byte[SaltSize];
                    byte[] expected = new byte[HashSize];
                    Buffer.BlockCopy(payload, 4, salt, 0, SaltSize);
                    Buffer.BlockCopy(payload, 4 + SaltSize, expected, 0, HashSize);

                    byte[] actual = DerivePbkdf2(input, salt, iterations, HashSize);
                    return FixedTimeEquals(expected, actual);
                }
                catch (FormatException)
                {
                    return false;
                }
            }

            // Backwards compatibility with legacy SHA-256 PinHash created by LoginWindow
            string legacyHash = JsonSettingsService.ComputePinHash(input);
            byte[] legacyA = Encoding.UTF8.GetBytes(legacyHash);
            byte[] legacyB = Encoding.UTF8.GetBytes(storedHash);
            return FixedTimeEquals(legacyA, legacyB);
        }

        private static byte[] DerivePbkdf2(string password, byte[] salt, int iterations, int bytes)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return kdf.GetBytes(bytes);
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private void SubscribeSystemEvents()
        {
            if (_subscribed)
            {
                return;
            }
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            _subscribed = true;
        }

        private void UnsubscribeSystemEvents()
        {
            if (!_subscribed)
            {
                return;
            }
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _subscribed = false;
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (_settings != null && !_settings.LockOnWindowsSessionLock)
            {
                return;
            }
            if (e.Reason == SessionSwitchReason.SessionLock ||
                e.Reason == SessionSwitchReason.RemoteDisconnect ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect)
            {
                RequestAutoLock();
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (_settings != null && !_settings.LockOnWindowsSuspend)
            {
                return;
            }
            if (e.Mode == PowerModes.Suspend)
            {
                RequestAutoLock();
            }
        }

        private void RequestAutoLock()
        {
            Lock();
            EventHandler handler = AutoLockRequested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RaiseLockStateChanged()
        {
            EventHandler handler = LockStateChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            // Critical: SystemEvents is static and retains strong references until unsubscribed
            UnsubscribeSystemEvents();
        }
    }
}
