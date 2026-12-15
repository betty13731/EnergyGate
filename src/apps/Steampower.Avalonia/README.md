# Steampower.Avalonia

Отдельный настольный клиент Steampower на Avalonia 12.1.6. Клиент переиспользует `EnergyGate.Clients.Common` и бизнес-сервисы; отдельный клиент мониторинга `EnergyGate.Apps.Avalonia12` не используется и не изменяется.

## Возможности

- Семь рабочих вкладок: расчёт баланса, СПП, итоги, приборы с дневной расшифровкой и графиком, ввод показаний, шаблоны и порты с PDF-схемой.
- Выбор периода, обновление расчёта и статусы подключений к базам.
- Сверка точек, изменение вводимых показаний и операции с архивом и шаблонами.
- Расчёт Steampower через WebAPI с отображением этапов, предупреждением о неполных показаниях и подтверждением создания или замены архива. Период передаётся в запросе и не отображается отдельным этапом.
- Экспорт Excel, постраничный предпросмотр с сохранением в PDF и печатью. Отправка отчётов по email временно отключена.
- Диалоги, выбор файлов и буфер обмена работают через асинхронные Avalonia API.

Палитра повторяет WPF-клиент: `#15AEFD`, `#0574AF`, `#5E5E5E`, белый фон и чередование строк `#F3F7FA`.

Телеметрия Avalonia собирается только во время сборки. Чтобы отключить её для текущего пользователя Windows, задайте переменную окружения `AVALONIA_TELEMETRY_OPTOUT=1` и перезапустите Visual Studio.

## Настройка

WPF и Avalonia используют общий файл `src\apps\Steampower.Settings\appsettings.json`, копируемый при сборке в каталог каждого клиента. Локальные реквизиты храните в `src\apps\Steampower.Settings\appsettings.Local.json`: файл игнорируется Git, копируется рядом с приложением и перекрывает общие настройки. Переменные среды имеют приоритет над обоими JSON-файлами. Не добавляйте локальный файл в репозиторий.

Логирование обоих клиентов Steampower выполняет общий `RollingFileLoggerProvider`; параметры, уровни, ротация и формат записей описаны в разделе [Журналирование](../../../README.md#журналирование). Настройки Steampower находятся в `src\apps\Steampower.Settings\appsettings.json`.

Для Steampower расчёта используется WebAPI (`DeviceData:Mode=WebApi`, `WebService:BaseUrl`). Клиент Avalonia не подключает локальные MySQL DbContext для расчётных операций; доступ к MySQL настраивается у WebService. Опрос физических приборов остаётся клиентским. Описание API, структуры запросов и статуса реализации приведено в [едином плане WebAPI](../../../EnergyGate.WebArchitecture.Plan.md).

Имена переменных для основной базы, например:

```text
DbConnectionOptions__Development__Server
DbConnectionOptions__Development__Port
DbConnectionOptions__Development__User
DbConnectionOptions__Development__Password
DbConnectionOptions__Development__Database
```

Для Development-архива используйте `ArchiveDbOptions__Development__Server`, `ArchiveDbOptions__Development__Port`, `ArchiveDbOptions__Development__User`, `ArchiveDbOptions__Development__Password` и `ArchiveDbOptions__Development__Database`. В Production параметры подключения берутся из `DbConnectionOptions__Production`; при необходимости отдельные параметры архива задаются через `ArchiveDbOptions__Production__*`. Настройки email не требуются: отправка отчетов отключена в обоих клиентах.

## Сборка

```powershell
dotnet build src\apps\Steampower.Avalonia\Steampower.Avalonia.csproj
dotnet run --project src\apps\Steampower.Avalonia\Steampower.Avalonia.csproj
```
