import { useState } from 'react';
import { Check, Copy, Download, Package } from 'lucide-react';

const BUILD_COMMANDS = `nuget restore Rorno.sln
msbuild Rorno.sln /p:Configuration=Release /p:Platform="Any CPU"`;

const NUGET_PACKAGES = [
  { id: 'Newtonsoft.Json', version: '13.0.3', role: 'Сериализация JSON-настроек и ответов API' },
  { id: 'System.Data.SQLite.Core', version: '1.0.118.0', role: 'Локальная база SQLite (избранное, история, загрузки)' },
  { id: 'Stub.System.Data.SQLite.Core.NetFramework', version: '1.0.118.0', role: 'MSBuild targets и нативные библиотеки SQLite x86/x64' },
];

const NAMESPACE_MAP = [
  { ns: 'Rorno.App', files: 'App.xaml, App.xaml.cs' },
  { ns: 'Rorno.Views', files: 'LoginWindow.xaml(.cs), MainWindow.xaml(.cs)' },
  { ns: 'Rorno.ViewModels', files: 'ObservableObject, RelayCommand, MainViewModel, HomeViewModel, SettingsViewModel' },
  { ns: 'Rorno.Models', files: 'AppEnums, AppSettings, CardFieldConfig, PostItem' },
  { ns: 'Rorno.Services', files: 'ThemeService, NavigationService, JsonSettingsService, SqliteStorageService, Rule34Client' },
  { ns: 'Rorno.Converters', files: 'BoolToVisibilityConverter (+ Inverse / NullOrEmpty)' },
  { ns: 'Rorno.Controls', files: 'YouTubePlayerControl.xaml(.cs)' },
];

export function BuildGuidePanel() {
  const [copied, setCopied] = useState(false);

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(BUILD_COMMANDS);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      setCopied(false);
    }
  };

  return (
    <div className="mx-auto w-full max-w-[1040px] space-y-5 px-4 py-6 md:px-6" data-testid="build-guide">
      <div
        className="flex flex-wrap items-center justify-between gap-4 border p-6"
        style={{
          background: 'var(--r-surface)',
          borderColor: 'var(--r-border)',
          borderRadius: 'var(--r-radius)',
        }}
      >
        <div>
          <h2 className="text-xl font-bold tracking-tight" style={{ color: 'var(--r-text)' }}>
            Сборка Rorno (.NET Framework 4.7.2)
          </h2>
          <p className="mt-1 text-[13px]" style={{ color: 'var(--r-text-secondary)' }}>
            Чистый проект C# 7.3 для Visual Studio 2019 / 2022 без старых пространств имён и без зависимости от WinForms.
          </p>
        </div>
        <a
          href="/api/wpf/download"
          className="inline-flex h-10 items-center gap-2 px-5 text-[13px] font-semibold whitespace-nowrap transition-opacity hover:opacity-90"
          style={{
            background: 'var(--r-accent)',
            color: 'var(--r-accent-text)',
            borderRadius: 'var(--r-radius-inner)',
          }}
        >
          <Download className="h-4 w-4" />
          <span>Скачать Rorno-WPF.zip</span>
        </a>
      </div>

      {/* NuGet Packages */}
      <section
        className="overflow-hidden border"
        style={{
          background: 'var(--r-surface)',
          borderColor: 'var(--r-border)',
          borderRadius: 'var(--r-radius)',
        }}
      >
        <div className="flex items-center gap-2 border-b px-5 py-3.5" style={{ borderColor: 'var(--r-border)' }}>
          <Package className="h-4 w-4" style={{ color: 'var(--r-accent)' }} />
          <h3 className="text-[13.5px] font-semibold" style={{ color: 'var(--r-text)' }}>
            NuGet-пакеты (packages.config)
          </h3>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full border-collapse text-left text-[13px]">
            <thead>
              <tr className="border-b text-[11px] uppercase tracking-[0.05em]" style={{ borderColor: 'var(--r-border)', color: 'var(--r-text-muted)' }}>
                <th className="px-5 py-2.5 font-semibold">Пакет</th>
                <th className="px-5 py-2.5 font-semibold">Версия</th>
                <th className="px-5 py-2.5 font-semibold">Назначение</th>
              </tr>
            </thead>
            <tbody>
              {NUGET_PACKAGES.map((pkg) => (
                <tr key={pkg.id} className="border-b last:border-b-0" style={{ borderColor: 'var(--r-border)' }}>
                  <td className="font-mono-tabular px-5 py-3 font-medium" style={{ color: 'var(--r-text)' }}>
                    {pkg.id}
                  </td>
                  <td className="font-mono-tabular px-5 py-3" style={{ color: 'var(--r-text-secondary)' }}>
                    {pkg.version}
                  </td>
                  <td className="px-5 py-3" style={{ color: 'var(--r-text-secondary)' }}>
                    {pkg.role}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {/* Steps + CLI */}
      <div className="grid grid-cols-1 gap-5 md:grid-cols-[1fr_1.1fr]">
        <section
          className="border p-5"
          style={{
            background: 'var(--r-surface)',
            borderColor: 'var(--r-border)',
            borderRadius: 'var(--r-radius)',
          }}
        >
          <h3 className="text-[13.5px] font-semibold" style={{ color: 'var(--r-text)' }}>
            Шаги в Visual Studio
          </h3>
          <ol className="mt-3 list-decimal space-y-2.5 pl-5 text-[13px] leading-relaxed" style={{ color: 'var(--r-text-secondary)' }}>
            <li>Распакуйте <span className="font-mono-tabular">Rorno-WPF.zip</span> и откройте <span className="font-mono-tabular">Rorno.sln</span>.</li>
            <li>Убедитесь, что установлен Targeting Pack <strong>.NET Framework 4.7.2</strong>.</li>
            <li>ПКМ по решению → <strong>Восстановить пакеты NuGet</strong>.</li>
            <li>Нажмите <span className="font-mono-tabular">Ctrl+Shift+B</span> для сборки в <strong>Debug</strong> или <strong>Release</strong>.</li>
            <li>Настройки сохраняются в <span className="font-mono-tabular">%AppData%\Rorno\settings.json</span> (ключ шифруется DPAPI), база — в <span className="font-mono-tabular">rorno.db</span>.</li>
          </ol>
        </section>

        <section
          className="border p-5"
          style={{
            background: 'var(--r-surface)',
            borderColor: 'var(--r-border)',
            borderRadius: 'var(--r-radius)',
          }}
        >
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-[13.5px] font-semibold" style={{ color: 'var(--r-text)' }}>
              Сборка через CLI
            </h3>
            <button
              type="button"
              onClick={handleCopy}
              className="inline-flex h-7 cursor-pointer items-center gap-1.5 border px-2.5 text-xs transition-colors"
              style={{
                background: 'var(--r-elevated)',
                borderColor: 'var(--r-border)',
                color: 'var(--r-text)',
                borderRadius: 'var(--r-radius-inner)',
              }}
            >
              {copied ? <Check className="h-3.5 w-3.5" style={{ color: 'var(--r-success)' }} /> : <Copy className="h-3.5 w-3.5" />}
              <span>{copied ? 'Скопировано' : 'Копировать'}</span>
            </button>
          </div>
          <pre
            className="font-mono-tabular mt-3 overflow-x-auto whitespace-pre-wrap break-words border p-3.5 text-[11.5px] leading-relaxed"
            style={{
              background: 'var(--r-window)',
              borderColor: 'var(--r-border)',
              color: 'var(--r-text)',
              borderRadius: 'var(--r-radius-inner)',
            }}
          >
            {BUILD_COMMANDS}
          </pre>
        </section>
      </div>

      {/* Namespace Map */}
      <section
        className="border p-5"
        style={{
          background: 'var(--r-surface)',
          borderColor: 'var(--r-border)',
          borderRadius: 'var(--r-radius)',
        }}
      >
        <h3 className="text-[13.5px] font-semibold" style={{ color: 'var(--r-text)' }}>
          Единая карта пространств имён Rorno.*
        </h3>
        <div className="mt-3">
          {NAMESPACE_MAP.map((row) => (
            <div
              key={row.ns}
              className="flex flex-col gap-1 border-b py-2.5 last:border-b-0 sm:flex-row sm:items-center sm:justify-between"
              style={{ borderColor: 'var(--r-border)' }}
            >
              <span className="font-mono-tabular text-xs font-semibold" style={{ color: 'var(--r-text)' }}>
                {row.ns}
              </span>
              <span className="text-xs" style={{ color: 'var(--r-text-secondary)' }}>
                {row.files}
              </span>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
