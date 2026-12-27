using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Rorno.Models;
using Rorno.Services;
using Rorno.ViewModels;
using Rorno.Views;

namespace Rorno.App
{
    public partial class RornoApplication : Application
    {
        private const string SingleInstanceMutexName = "Local\\Rorno.Desktop.SingleInstance.v1";
        private const string RestoreWindowEventName = "Local\\Rorno.Desktop.RestoreWindow.v1";

        private Mutex _instanceMutex;
        private EventWaitHandle _restoreEvent;
        private CancellationTokenSource _ipcCts;
        private bool _ownsMutex;

        private JsonSettingsService _settingsService;
        private SqliteStorageService _storageService;

        /// <summary>
        /// True only when the user explicitly clicks "Выход" in the tray menu.
        /// </summary>
        public bool IsExplicitExit { get; private set; }

        public void RequestExplicitExit()
        {
            IsExplicitExit = true;
            Shutdown(0);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // Enforce single instance; second launch signals the existing window to restore from tray
            bool createdNew;
            _instanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            if (!createdNew)
            {
                try
                {
                    using (EventWaitHandle existing = EventWaitHandle.OpenExisting(RestoreWindowEventName))
                    {
                        existing.Set();
                    }
                }
                catch
                {
                }
                _instanceMutex.Dispose();
                _instanceMutex = null;
                Shutdown(0);
                return;
            }
            _ownsMutex = true;

            _restoreEvent = new EventWaitHandle(false, EventResetMode.AutoReset, RestoreWindowEventName);
            _ipcCts = new CancellationTokenSource();
            StartRestoreListener(_ipcCts.Token);

            base.OnStartup(e);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 64;
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.UseNagleAlgorithm = false;

            DispatcherUnhandledException += (sender, args) =>
            {
                MessageBox.Show(
                    "Непредвиденная ошибка Rorno:\n" + args.Exception.Message,
                    "Rorno",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            _settingsService = new JsonSettingsService();
            AppSettings settings = _settingsService.Load();

            ThemeService.ApplyTheme(settings.Theme);
            ThemeService.ApplyFont(settings.AppFont);
            ThemeService.ApplyCornerRadius(settings.CornerRadius);
            ThemeService.ApplyPerformanceMode(settings.PerformanceMode);
            Rorno.Converters.FastImageConverter.QualityMode = settings.PreviewQuality;
            MediaCacheService.SetMaxVideoCacheMb(settings.MaxVideoCacheMb > 0 ? settings.MaxVideoCacheMb : 1536);
            MediaCacheService.ApplyTurboStream(settings.EnableTurboStream, settings.PreferredVideoQuality);
            MediaCacheService.SetPinnedVideoUrls(settings.PinnedVideoUrls);
            SoundEffectService.IsEnabled = settings.EnableUiSounds;
            MediaCacheService.EnsureDirectories();
            MediaCacheService.CleanupTempFiles(settings.DownloadFolder);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Environment.SetEnvironmentVariable("PreLoadSQLite_BaseDirectory", baseDir);

            string dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Rorno",
                "rorno.db");
            _storageService = new SqliteStorageService(dbPath);
            try
            {
                _storageService.Initialize();
            }
            catch (EntryPointNotFoundException ex)
            {
                string arch = Environment.Is64BitProcess ? "x64" : "x86";
                string managedPath = Path.Combine(baseDir, "System.Data.SQLite.dll");
                string interopSubPath = Path.Combine(baseDir, arch, "SQLite.Interop.dll");
                string interopRootPath = Path.Combine(baseDir, "SQLite.Interop.dll");
                string msg =
                    "Несовпадение версий System.Data.SQLite.dll и SQLite.Interop.dll!\n\n" +
                    "Ошибка: " + ex.Message + "\n\n" +
                    "Ожидается: System.Data.SQLite.Core 1.0.118.0 (Stub.System.Data.SQLite.Core.NetFramework 1.0.118.0)\n" +
                    "Процесс: " + arch + "\n" +
                    "Managed DLL: " + (File.Exists(managedPath) ? managedPath : "не найден") + "\n" +
                    "Interop (" + arch + "): " + (File.Exists(interopSubPath) ? interopSubPath : "не найден") + "\n" +
                    "Interop (корень bin): " + (File.Exists(interopRootPath) ? interopRootPath + " (УДАЛИТЕ!)" : "нет") + "\n\n" +
                    "Решение: удалите папки bin и obj, выполните Restore NuGet Packages для версии 1.0.118.0 и сделайте Rebuild Solution.";
                MessageBox.Show(msg, "Rorno — Ошибка SQLite", MessageBoxButton.OK, MessageBoxImage.Error);
                RequestExplicitExit();
                return;
            }

            if (settings.RememberSession && !string.IsNullOrWhiteSpace(settings.LastUserLogin))
            {
                OpenMainWindow(settings);
                return;
            }

            LoginWindow loginWindow = new LoginWindow(_settingsService, settings);
            bool? accepted = loginWindow.ShowDialog();
            if (accepted == true)
            {
                OpenMainWindow(_settingsService.Load());
            }
            else
            {
                RequestExplicitExit();
            }
        }

        private void StartRestoreListener(CancellationToken token)
        {
            Task.Run(() =>
            {
                WaitHandle[] handles = new WaitHandle[] { _restoreEvent, token.WaitHandle };
                while (!token.IsCancellationRequested)
                {
                    int index = WaitHandle.WaitAny(handles);
                    if (index == 0)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            MainWindow win = MainWindow as MainWindow;
                            if (win != null)
                            {
                                win.RestoreFromTray();
                            }
                        }));
                    }
                    else
                    {
                        break;
                    }
                }
            }, token);
        }

        private void OpenMainWindow(AppSettings settings)
        {
            NavigationService navigationService = new NavigationService();
            Rule34Client apiClient = new Rule34Client();
            MainViewModel mainViewModel = new MainViewModel(
                _settingsService,
                _storageService,
                apiClient,
                navigationService,
                settings);

            MainWindow mainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            mainWindow.AttachAppServices(_settingsService, _storageService, settings);
            MainWindow = mainWindow;
            // Explicit shutdown keeps the app alive when hidden in the system tray
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_ipcCts != null)
            {
                _ipcCts.Cancel();
                _ipcCts.Dispose();
                _ipcCts = null;
            }
            if (_restoreEvent != null)
            {
                _restoreEvent.Dispose();
                _restoreEvent = null;
            }
            if (_storageService != null)
            {
                _storageService.Dispose();
                _storageService = null;
            }
            if (_instanceMutex != null)
            {
                if (_ownsMutex)
                {
                    try
                    {
                        _instanceMutex.ReleaseMutex();
                    }
                    catch
                    {
                    }
                }
                _instanceMutex.Dispose();
                _instanceMutex = null;
            }
            base.OnExit(e);
        }
    }
}
