# Rorno — WPF Desktop Application (.NET Framework 4.7.2)

Чистый ребилд после миграции на единое пространство имён `Rorno.*` (`Rorno.App`, `Rorno.Views`, `Rorno.ViewModels`, `Rorno.Models`, `Rorno.Services`, `Rorno.Converters`, `Rorno.Controls`).

## NuGet-пакеты

- `Newtonsoft.Json` `13.0.3`
- `System.Data.SQLite.Core` `1.0.118.0`
- `Stub.System.Data.SQLite.Core.NetFramework` `1.0.118.0`

## Сборка в Visual Studio

1. Откройте `Rorno.sln` в Visual Studio 2019 или 2022 (установлен компонент **Разработка классических приложений .NET** и Targeting Pack **.NET Framework 4.7.2**).
2. В обозревателе решений нажмите правой кнопкой по решению `Rorno` → **Восстановить пакеты NuGet** (`Restore NuGet Packages`).
3. Выберите конфигурацию `Debug | Any CPU` или `Release | Any CPU` и выполните **Сборка → Собрать решение** (`Ctrl+Shift+B`).
4. Ожидаемый результат: `0 ошибок`, `0 предупреждений`, `0 XAML Binding Failures`.

## Командная строка (MSBuild / NuGet CLI)

```powershell
nuget restore Rorno.sln
msbuild Rorno.sln /p:Configuration=Release /p:Platform="Any CPU"
```

## Безопасность и локальные данные

- Настройки и зашифрованный ключ API (Windows DPAPI `DataProtectionScope.CurrentUser`): `%AppData%\Rorno\settings.json`.
- База данных SQLite (избранное, история, скачанные посты): `%AppData%\Rorno\rorno.db`.
- Диалог выбора папки использует `Microsoft.Win32.OpenFileDialog` без зависимости от `System.Windows.Forms`.
