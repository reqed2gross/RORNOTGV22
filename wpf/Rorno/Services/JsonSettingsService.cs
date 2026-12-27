using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Rorno.Models;

namespace Rorno.Services
{
    public class JsonSettingsService
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Rorno.Dpapi.Key.v1");
        private readonly string _settingsPath;

        public string SettingsPath
        {
            get { return _settingsPath; }
        }

        public JsonSettingsService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "Rorno");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            _settingsPath = Path.Combine(dir, "settings.json");
        }

        public AppSettings Load()
        {
            AppSettings settings;
            if (!File.Exists(_settingsPath))
            {
                settings = new AppSettings();
                settings.DownloadFolder = GetDefaultDownloadsFolder();
                return settings;
            }

            try
            {
                string json = File.ReadAllText(_settingsPath, Encoding.UTF8);
                settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
            }
            catch (Exception)
            {
                settings = new AppSettings();
            }

            if (string.IsNullOrWhiteSpace(settings.DownloadFolder))
            {
                settings.DownloadFolder = GetDefaultDownloadsFolder();
            }

            if (settings.CardFields == null || settings.CardFields.Count == 0)
            {
                settings.CardFields = AppSettings.CreateDefaultCardFields();
            }
            else
            {
                settings.CardFields = DeduplicateCardFields(settings.CardFields);
            }

            settings.ApiKeyPlain = UnprotectSecret(settings.ProtectedApiKey);
            return settings;
        }

        private static System.Collections.ObjectModel.ObservableCollection<CardFieldConfig> DeduplicateCardFields(
            System.Collections.ObjectModel.ObservableCollection<CardFieldConfig> fields)
        {
            System.Collections.ObjectModel.ObservableCollection<CardFieldConfig> clean =
                new System.Collections.ObjectModel.ObservableCollection<CardFieldConfig>();
            System.Collections.Generic.HashSet<CardFieldKey> seenBuiltIn =
                new System.Collections.Generic.HashSet<CardFieldKey>();
            System.Collections.Generic.HashSet<string> seenCustomLabels =
                new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (CardFieldConfig field in fields)
            {
                if (field == null)
                {
                    continue;
                }
                if (field.FieldKey == CardFieldKey.Custom)
                {
                    string key = (field.Label ?? string.Empty).Trim();
                    if (!seenCustomLabels.Add(key))
                    {
                        continue;
                    }
                }
                else if (!seenBuiltIn.Add(field.FieldKey))
                {
                    continue;
                }
                clean.Add(field);
            }

            return clean.Count > 0 ? clean : AppSettings.CreateDefaultCardFields();
        }

        public void Save(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            settings.ProtectedApiKey = ProtectSecret(settings.ApiKeyPlain);

            string directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonConvert.SerializeObject(settings, Formatting.Indented);
            File.WriteAllText(_settingsPath, json, Encoding.UTF8);
        }

        public static string ProtectSecret(string plainText)
        {
            if (string.IsNullOrEmpty(plainText))
            {
                return string.Empty;
            }
            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] protectedBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }

        public static string UnprotectSecret(string protectedBase64)
        {
            if (string.IsNullOrWhiteSpace(protectedBase64))
            {
                return string.Empty;
            }
            try
            {
                byte[] protectedBytes = Convert.FromBase64String(protectedBase64);
                byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch (CryptographicException)
            {
                return string.Empty;
            }
            catch (FormatException)
            {
                return string.Empty;
            }
        }

        public static string ComputePinHash(string pin)
        {
            if (string.IsNullOrEmpty(pin))
            {
                return string.Empty;
            }
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes("RornoPin:" + pin);
                byte[] hash = sha.ComputeHash(bytes);
                return Convert.ToBase64String(hash);
            }
        }

        private static string GetDefaultDownloadsFolder()
        {
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            return Path.Combine(pictures, "Rorno");
        }
    }
}
