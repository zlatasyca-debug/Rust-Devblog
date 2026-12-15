# Rust Devblog (Rust Client Devblog Downloader)

Проект лаунчера и загрузчика сборок клиента и сервера Rust Devblog на WPF (.NET 10).

## Стек технологий
- **Платформа:** .NET 10.0 (WPF / Windows Desktop x64)
- **Язык:** C# 14.0
- **Зависимости:** `SteamKit2` (v3.4.0)

## Структура проекта
```
Rust Devblog/
├── Rust Devblog.sln               # Файл решения (Visual Studio / Rider / VS Code)
├── Rust Devblog.csproj            # Файл проекта WPF (.NET 10)
├── app.ico / rc.ico               # Иконки приложения
├── data/                          # Базы данных версий, протоколов и девблогов
│   ├── Client.json
│   ├── Server.json
│   └── Devblogs.json
└── Rust_Devblog/                  # Исходный код приложения
    ├── App.xaml / App.xaml.cs     # Точка входа WPF приложения
    ├── Models/                    # Модели данных
    │   ├── BuildGroup.cs
    │   ├── DepotInfo.cs
    │   ├── DevblogEntry.cs
    │   ├── DownloadPlatformTask.cs
    │   ├── OxideInfo.cs
    │   └── PatchInspectResult.cs
    ├── Services/                  # Бизнес-логика и сервисы
    │   ├── AppIdPatcher.cs        # Патчер AppID (клиент 252490 / сервер 258550 -> 480)
    │   ├── DepotFileDownloader.cs # Загрузчик депо через Steam CDN
    │   ├── JsonParser.cs          # Парсинг сборок и девблогов
    │   ├── LocalizationManager.cs # Многоязычная локализация (RU/EN)
    │   ├── ManifestCleanupManager.cs # Очистка временных манифестов
    │   └── SteamManager.cs        # Подключение к SteamKit2
    ├── Views/                     # Окна интерфейса (WPF XAML)
    │   ├── MainWindow.xaml / .cs
    │   ├── DownloadProgressWindow.xaml / .cs
    │   ├── PatcherWindow.xaml / .cs
    │   ├── RustMessageBox.xaml / .cs
    │   └── StartBatWindow.xaml / .cs
    └── Properties/
        └── AssemblyInfo.cs
```

## Сборка и запуск

### 1. Сборка проекта:
```bash
dotnet build
```

### 2. Запуск приложения:
```bash
dotnet run
```
или просто нажатием `F5` / `Ctrl+F5` в Visual Studio или Rider.

### 3. Публикация в один исполняемый файл (Single-File `.exe`, как оригинальный):
```bash
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true --self-contained false
```
Итоговый файл будет находиться в:
`bin/Release/net10.0-windows7.0/win-x64/publish/Rust Devblog.exe`
