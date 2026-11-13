# EnergyGate

EnergyGate — решение для опроса учетных приборов и учета энергоресурсов. `EnergyGate.sln` содержит несколько настольных клиентов, общие библиотеки инфраструктуры и бизнес-логики. Для Steampower доступны два UI-клиента — WPF и Avalonia; они используют общие ViewModel, контракты и расчетные сервисы.

## Содержание решения

```text
EnergyGate.sln
├── src/apps/
│   ├── Steampower.Wpf/              # Steampower для Windows (WPF)
│   ├── Steampower.Avalonia/         # Steampower на Avalonia
│   ├── EnergyGate.Apps.Avalonia12/  # клиент мониторинга на Avalonia 12 с иерархическим DataGrid
│   ├── EnergyGate.Apps.Wpf/         # WPF-клиент мониторинга опроса приборов
│   ├── EnergyGate.Apps.Avalonia/    # Avalonia-клиент мониторинга опроса приборов
│   ├── EnergyGate.Apps.Console/     # консольный/трей-клиент опроса
│   └── Steampower.Settings/         # общие appsettings для клиентов Steampower
├── src/libs/
│   ├── EnergyGate.Clients.Common/   # общие клиентские сервисы и ViewModel
│   ├── EnergyGate.Core/             # домен, доступ к данным, бизнес-логика
│   ├── EnergyGate.Common/           # настройки, перечисления и общие контракты
│   ├── EnergyGate.DeviceFactory/    # создание устройств и опрос портов/приборов
│   ├── EFCore.MySql/                # используемый в решении EF Core MySQL provider
│   ├── H.NotifyIcon/                # проекты/ресурсы иконок системного трея
│   └── thirdparty/                  # бинарные зависимости UI, подключенные проектами
├── docker/mysql/                    # локальная MySQL-среда для разработки
├── tools/Steampower.Audit/          # утилита аудита Steampower
└── Пояснительная_записка_Steampower.Wpf.md
```

Папка `Steampower.Settings` содержит общие настройки, но не является отдельным проектом solution. Имена проектов намеренно сохраняют существующее в репозитории написание `Domen` для доменной библиотеки.

## Клиенты

| Проект | Назначение | Технологии |
|---|---|---|
| `Steampower.Wpf` | Windows-клиент расчета и отчетов Steampower | WPF, `net10.0-windows` |
| `Steampower.Avalonia` | Клиент Steampower с платформенными UI-адаптерами | Avalonia 12.1.4, `net10.0`; проект задает RID для Windows, Linux и macOS |
| `EnergyGate.Apps.Avalonia12` | Клиент мониторинга устройств, построенный на основе `EnergyGate.Apps.Avalonia` | Avalonia 12.1.4, стандартные Fluent controls и `DataGrid` |
| `EnergyGate.Apps.Wpf` | WPF-интерфейс мониторинга опроса приборов и состояния сервиса | WPF, Generic Host, Material Design |
| `EnergyGate.Apps.Avalonia` | Отдельный Avalonia-клиент мониторинга устройств | Avalonia 11.3.x, `net10.0`; это не клиент `Steampower.Avalonia` |
| `EnergyGate.Apps.Console` | Хост фонового опроса с консольным управлением и иконкой в системном трее | Generic Host, `net10.0` |

Клиенты `EnergyGate.Apps.*` и `Steampower.*` — разные приложения. Их не следует смешивать при запуске или переносе UI: у них разные экраны, версии Avalonia и состав сценариев.

`EnergyGate.Apps.Avalonia12` сохраняет сценарий мониторинга и переключения режима опроса исходного Avalonia-клиента. Он использует стандартные контролы Avalonia вместо FluentAvalonia, Ursa, Semi.Avalonia и StatusBar.Avalonia. Иерархия портов и счетчиков строится как список видимых строк внутри Avalonia `DataGrid`: вложенность показана отступами, а кнопки раскрывают и сворачивают порт. Параметры подключения задаются в `src\apps\EnergyGate.Apps.Avalonia12\appsettings.json` или локальном `appsettings.Local.json`; секреты в общий файл не помещаются.

### Возможности Steampower

Основной рабочий интерфейс имеет вкладки расчета баланса, отчета СПП, итогов баланса, приборов, ввода данных и шаблонов. В нем доступны выбор отчетного периода, аудит состояния точек, операции с архивом и шаблонами, дневная детализация и график выбранного прибора.

Расчет использует профильные значения `power` и показания счетчиков `energy`. Структуры баланса и СПП задаются деревьями шаблонов; результаты могут быть просмотрены и экспортированы. Общие сервисы формируют PDF и Excel, включая иконки и уровни вложенности строк дерева. Табличный предпросмотр Avalonia строится из модели отчета; PDF отображается через PDF viewer. Отправка отчетов по email в клиентах не реализована.

Подробное описание расчета, периодов, дневной детализации, архива и клиентского предпросмотра: [пояснительная записка Steampower](Пояснительная_записка_Steampower.Wpf.md).

## Архитектура и потоки данных

Решение разделено на UI, общую клиентскую инфраструктуру, бизнес-логику и доступ к данным:

```text
WPF / Avalonia / Console clients
              │
              ▼
EnergyGate.Clients.Common
(shared DI registration, ViewModels, client services, reports)
              │
       ┌──────┴───────────────┐
       ▼                      ▼
EnergyGate.DeviceFactory   EnergyGate.Core.BusinessLogic
(device/port polling)      (Steampower workflows/calculation)
                                  │
                                  ▼
                    Core.DataAccess + Core.Domen
                                  │
                                  ▼
                         MySQL databases
```

Основные проекты и границы ответственности:

- **`EnergyGate.Clients.Common`** — общие MVVM-модели, сообщения Messenger, регистрация DI, конфигурация и логирование, общие диалоги/контракты, клиентские фасады, отчетные workflow, PDF- и Excel-экспорт.
- **`EnergyGate.Core.BusinessLogic`** — операции с точками и виртуальными портами, Steampower-расчеты и workflow, CRUD структуры шаблонов, кэширование расчета. Кэш Steampower поддерживает SQLite и LiteDB; выбор задается `CalculationCache:DbProvider`.
- **`EnergyGate.Core.DataAccess`** — EF Core контексты и конфигурации сущностей для рабочей БД, данных точек и архивов.
- **`EnergyGate.Core.Domen`** — сущности `AccPoint`, `VirtualPort`, `Power`, `Energy`, `TreeSchema`, `ArchTreeSchema` и связанные типы.
- **`EnergyGate.Common`** — настройки подключения и приложения, статусы, перечисления и общие абстракции.
- **`EnergyGate.DeviceFactory`** — фабрики соединений/устройств и реализация циклического и периодического опроса. В исходниках есть драйверы для семейств Mercury 201/230/234 и SetPsch, а также последовательные и TCP-соединения.
- **`EFCore.MySql`** — MySQL-провайдер EF Core, используемый слоями доступа к данным.

Для опроса `DevicesProcessingService` получает виртуальные порты через `PollService`, передает изменения состояния клиентам сообщениями Messenger и сохраняет обновленные данные через сервисы бизнес-логики. В Steampower клиентские команды обращаются к общему фасаду; расчетный workflow отдельно сообщает этапы, результаты аудита, запросы подтверждения и ошибки.

### Данные Steampower

Рабочая и архивная БД настраиваются отдельно. `DevicesContext` содержит учетные точки, типы приборов, параметры и виртуальные порты; `PointDataContext` обслуживает временные ряды; `ArchivesContext` работает со структурой шаблонов и архивными снимками. Основные таблицы временных рядов — `power` и `energy`; структура шаблонов и архивов хранится в `tree_schema`, `archs` и `arch_tree_schema`.

Steampower-клиенты объединяют привязку портов в одной вкладке «Порты» с PDF-схемой предприятия из `EnergyGate.Clients.Common/Resources`. Щелчок по схеме ставит предварительный маркер, который можно сохранить или удалить. Описание порта в списке формируется из DTO порта и параметров соединения в том же формате, что и в `DevicesPageView`. Список показывает сводное количество доступных и недоступных счетчиков, а подробный перечень лениво загружается при выборе порта; проверка доступности выполняется отдельно асинхронно.

Координаты схемы хранятся в JSON-колонке `coms.Coordinates`: `schematic` содержит `pageIndex` и нормированные `x`/`y` от 0 до 1. Для существующей БД выполните `src\libs\EnergyGate.Core\EnergyGate.Core.DataAccess\Scripts\AddVirtualPortCoordinates.sql`.

Расчетные значения баланса и СПП зависят от выбранного периода, типа измерения, коэффициентов и дерева шаблона. При работе с архивом приложение позволяет выбрать источник структуры и запустить проверку/пересчет через пользовательский workflow. Перед любыми операциями с данными необходимо удостовериться, что приложение подключено к нужной среде и базе.

## Конфигурация и безопасность

Проекты используют конфигурацию из JSON и переменных среды. Общие клиенты загружают `appsettings.json`, необязательный `appsettings.Local.json` и переменные среды; локальные файлы предназначены для разработки и не должны попадать в репозиторий. Для Steampower общие JSON-файлы находятся в `src\apps\Steampower.Settings` и копируются в выходные каталоги WPF/Avalonia-клиентов. Другие приложения имеют собственные конфигурационные файлы.

Основные разделы настроек:

- `AppOptions:Development` выбирает окружение для основной БД;
- `DbConnectionOptions:Development` и `DbConnectionOptions:Production` задают подключения к рабочей БД;
- `ArchiveDbOptions` задает отдельное подключение к архивной БД;
- `CalculationCache:DbProvider` выбирает SQLite или LiteDB для кэша Steampower;
- `ConnectOptions` содержит настройки последовательных и TCP-подключений;
- `LoggerOptions` содержит параметры журналирования.

### Журналирование

Клиенты используют собственный `RollingFileLoggerProvider` через стандартный `Microsoft.Extensions.Logging.ILogger`. Записи выводятся в консоль и/или файл. При стандартных настройках файлы создаются в каталоге `logs` относительно рабочего каталога приложения, по одному файлу на день: например, `logs/log-20261106.txt`. По умолчанию сохраняются 14 последних файлов. Файловая запись выполняется в фоновом потоке; при завершении приложения очередь записей сбрасывается.

Параметры находятся в разделе `LoggerOptions` конфигурации приложения (например, `src\apps\Steampower.Settings\appsettings.json` для Steampower):

| Параметр | Назначение |
|---|---|
| `EnableConsole`, `EnableFile` | Включают вывод в консоль и файл. |
| `MinimumLevel` | Минимальный уровень: `Trace`, `Debug`, `Information`, `Warning`, `Error` или `Critical`. |
| `MinimumLevelOverrides` | Переопределяет минимальный уровень для категорий, например `Microsoft.EntityFrameworkCore`. |
| `LogFileUrl` | Базовый путь и имя файла; суффикс периода добавляется автоматически. |
| `FileRollingInterval` | Период ротации: `Infinite`, `Year`, `Month`, `Day`, `Hour` или `Minute`. |
| `RetainedFileCountLimit` | Максимальное количество сохраняемых файлов; `null` отключает ограничение. |
| `UseAsyncFile` | Выполняет запись в файл в фоновом потоке. |
| `OutputTemplate` | Формат строки; поддерживаются `{Timestamp:yyyy-MM-dd HH:mm:ss}`, `{Level:u3}`, `{Message:lj}`, `{Exception}`, `{NewLine}`, `{SourceContext}`, `{EventId}` и `{Scope}`. |

Уровень задается через `MinimumLevel`, а исключения для категорий — через `MinimumLevelOverrides`. Пример ежедневной настройки уже содержится в appsettings-файлах клиентов; обычно достаточно изменить нужный раздел `LoggerOptions`.

Переменные среды связывают вложенные ключи конфигурации через двойное подчеркивание, например `AppOptions__Development`. Не фиксируйте пароли и рабочие строки подключения в README, коде или общих файлах настроек. Секреты храните вне репозитория и проверяйте целевое окружение до запуска операций записи или пересчета.

Для разработки данные MySQL берутся из production-сервера `stpe` (`192.168.150.146`) и загружаются в development Docker MySQL, доступный по адресам `192.168.215.5` и `127.0.0.1`. Production — источник данных, Docker MySQL — среда разработки.

Для локальной разработки с MySQL см. [инструкции Docker](docker/mysql/README.md). Параметры из локальной compose-конфигурации предназначены только для разработки и не должны использоваться в production.

## Сборка и запуск

Требуется .NET 10 SDK. Из корня репозитория:

```powershell
dotnet restore EnergyGate.sln
dotnet build EnergyGate.sln
```

Запуск приложений:

```powershell
# Steampower на Avalonia
dotnet run --project src\apps\Steampower.Avalonia\Steampower.Avalonia.csproj

# Steampower на WPF (Windows)
dotnet run --project src\apps\Steampower.Wpf\Steampower.Wpf.csproj

# Клиенты мониторинга/опроса
dotnet run --project src\apps\EnergyGate.Apps.Avalonia12\EnergyGate.Apps.Avalonia12.Client.csproj
dotnet run --project src\apps\EnergyGate.Apps.Avalonia\EnergyGate.Apps.Avalonia.Client.csproj
dotnet run --project src\apps\EnergyGate.Apps.Wpf\EnergyGate.Apps.Wpf.Client.csproj
dotnet run --project src\apps\EnergyGate.Apps.Console\EnergyGate.Apps.Console.Client.csproj
```

WPF-приложения предназначены для Windows. Для запуска Steampower необходимы корректные настройки БД; доступность и конфигурация физических приборов дополнительно требуются для сценариев опроса. Отдельные тестовые проекты в `EnergyGate.sln` сейчас не включены.

## Полезные документы

- [Пояснительная записка Steampower](Пояснительная_записка_Steampower.Wpf.md) — алгоритмы расчета, периоды, дневная расшифровка и особенности клиентов.
- [Локальный MySQL через Docker](docker/mysql/README.md) — запуск тестовой БД для разработки.
- [Steampower Avalonia](src/apps/Steampower.Avalonia/README.md) — заметки по отдельному Avalonia-клиенту.
