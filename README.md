# EnergyGate

EnergyGate — решение для опроса учетных приборов и учета энергоресурсов. `EnergyGate.sln` содержит несколько настольных клиентов, общие библиотеки инфраструктуры и бизнес-логики. Для Steampower доступны два UI-клиента — WPF и Avalonia; они используют общие ViewModel, контракты и расчетные сервисы.

## Содержание решения

```text
EnergyGate.sln
├── src/apps/
│   ├── EnergyGate.Apps.Avalonia12/     # мониторинг опроса, Avalonia 12
│   ├── EnergyGate.Apps.Console/        # консольный хост опроса
│   ├── EnergyGate.WebService/           # HTTP-хост WebAPI
│   ├── Steampower.Avalonia/            # Steampower, Avalonia
│   ├── Steampower.Wpf/                 # Steampower, WPF
│   └── Steampower.Settings/            # настройки Steampower.Wpf и WebService
├── src/libs/EnergyGate.WebApi/          # HTTP endpoint-ы Metering и Steampower
├── src/libs/EnergyGate.Clients.Common.Tests/ # тесты бизнес-логики и gateway
├── docker/mysql/                        # локальная MySQL для разработки
└── Пояснительная_записка_Steampower.Wpf.md
```

В solution включено 15 проектов. `EnergyGate.WebService` — исполняемый HTTP-хост, `EnergyGate.WebApi` — библиотека маршрутов; оба не подключают клиентский polling. Папка `Steampower.Settings` содержит настройки WPF и WebService, но не является отдельным проектом. WPF-клиент мониторинга `EnergyGate.Apps.Wpf` в текущий solution не входит; поддерживаемый WPF-клиент в нём — `Steampower.Wpf`. Имена проектов намеренно сохраняют существующее в репозитории написание `Domen` для доменной библиотеки.

## Клиенты

| Проект | Назначение | Технологии |
|---|---|---|
| `Steampower.Wpf` | Windows-клиент расчета и отчетов Steampower | WPF, `net10.0-windows` |
| `Steampower.Avalonia` | Клиент Steampower с платформенными UI-адаптерами | Avalonia 12.1.6, `net10.0`; runtime выбирается для целевой платформы |
| `EnergyGate.Apps.Avalonia12` | Клиент мониторинга устройств и опроса | Avalonia 12.1.6, `net10.0` |
| `EnergyGate.Apps.Console` | Консольный хост сервисов опроса | Generic Host, `net10.0` |
| `EnergyGate.WebService` | Серверный HTTP-хост бизнес-логики | ASP.NET Core, `net10.0` |

Клиент мониторинга `EnergyGate.Apps.Avalonia12` и клиенты `Steampower.*` — разные приложения. Они используют общие библиотеки, но имеют разные экраны и сценарии. Старый клиент мониторинга Avalonia 11 удалён из solution.

### Возможности Steampower

В Avalonia доступны «Единый расчёт», «Точки», «Ввод данных» и «Шаблоны». WPF сохраняет отдельные представления расчёта. Обе платформы используют общие модели и бизнес-сервисы Steampower.

Расчет использует профильные значения `power` и показания счетчиков `energy`. Структуры баланса и СПП задаются деревьями шаблонов; результаты могут быть просмотрены и экспортированы. Общие сервисы формируют PDF и Excel, включая иконки и уровни вложенности строк дерева. Табличный предпросмотр Avalonia строится из модели отчета; PDF отображается через PDF viewer. Отправка отчетов по email в клиентах не реализована.

PDF-шаблон схемы находится в `src\libs\EnergyGate.Clients.Common\Resources\Схема предприятия.pdf`. Файл физически хранится в локальной рабочей копии, но `*.pdf` исключены из Git; чистый клон должен получить этот файл отдельно, иначе сборка `EnergyGate.Clients.Common` не найдёт embedded resource.

Подробное описание расчета, периодов, дневной детализации, архива и клиентского предпросмотра: [пояснительная записка Steampower](Пояснительная_записка_Steampower.Wpf.md).

## Архитектура и потоки данных

Решение разделено на UI, общую клиентскую инфраструктуру, бизнес-логику и доступ к данным:

```text
WPF / Console ──────────────────────────────────┐
                                                ▼
Avalonia ──► EnergyGate.Clients.Common.Avalonia ─► EnergyGate.Clients.Common
                                                       │
                                         ┌─────────────┴──────────────┐
                                         ▼                            ▼
                                EnergyGate.DeviceFactory    Core.BusinessLogic
                                                                      │
                                                                      ▼
                                                     Core.DataAccess + Core.Domen
                                                                      │
                                                                      ▼
                                                             MySQL databases
```

Основные проекты и границы ответственности:

- **`EnergyGate.Clients.Common`** — общие MVVM-модели, сообщения Messenger, клиентские DI-адаптеры, конфигурация и логирование, диалоги/контракты, фасады, отчетные workflow, PDF- и Excel-экспорт. UI, Messenger и polling регистрируются на клиентской стороне.
- **`EnergyGate.Core.BusinessLogic`** — операции с точками и виртуальными портами, Steampower-расчеты и workflow, CRUD структуры шаблонов и общие регистрации backend-сервисов. `EnergyGateServiceCollectionExtensions` предоставляет `AddEnergyGateCoreServices`, `AddEnergyGateDataServices`, `AddEnergyGateAutoMapper` и `AddEnergyGateSteampowerServices`, не регистрируя клиентский gateway или физический polling.
- **`EnergyGate.Core.DataAccess`** — EF Core контексты и конфигурации сущностей для рабочей БД, данных точек и архивов.
- **`EnergyGate.Core.Domen`** — сущности `AccPoint`, `VirtualPort`, `Power`, `Energy`, `TreeSchema`, `ArchTreeSchema` и связанные типы.
- **`EnergyGate.Common`** — настройки подключения и приложения, статусы, перечисления и общие абстракции.
- **`EnergyGate.DeviceFactory`** — фабрики соединений/устройств, драйверы приборов и реализация циклического и периодического опроса через последовательные и TCP-соединения.
- **`EnergyGate.Clients.Common.Avalonia`** — Avalonia-специфичные представления и UI-сервисы, отделенные от общей клиентской библиотеки.
- **`EnergyGate.WebApi`** — серверные HTTP endpoint-ы Metering и Steampower, валидация запросов и преобразование ответов; не содержит собственного хоста.
- **`EnergyGate.WebService`** — исполняемый ASP.NET Core-хост WebAPI; по умолчанию слушает loopback `http://127.0.0.1:5080` и не подключает физический polling.
- **`EFCore.MySql`** — локально включенный Pomelo-derived EF Core provider для MySQL/MariaDB.

Исходники `EnergyGate.Core.BusinessLogic` сгруппированы по области ответственности:

```text
EnergyGate.Core.BusinessLogic/
├── Common/       # Общие сервисы и контракты данных/портов
├── Polling/      # Контексты команд опроса и DTO приборов
└── Steampower/   # Расчёты, архивы, дерево, workflow и их контракты
```

**Перечисления EnergyGate централизованы** в `EnergyGate.Common/Enums/Enums.cs`; типы, принадлежащие сторонним библиотекам, остаются в своих проектах.

Физический опрос остаётся в клиенте. Console и Avalonia 12 выбирают `Data:Mode=Direct` (по умолчанию) или `Data:Mode=WebApi`. В режиме WebApi клиент подключается к `WebService:BaseUrl` (по умолчанию `http://127.0.0.1:5080`). Таймаут задаётся через `WebService:TimeoutSeconds` (по умолчанию 30 секунд). См. [план клиентского опроса и HTTP backend](EnergyGate.WebArchitecture.Plan.md) и [инструкцию Docker](docker/webservice/README.md).
│   ├── Steampower.Wpf/                 # Steampower, WPF
│   └── Steampower.Settings/            # настройки Steampower.Wpf и WebService
├── src/libs/
│   ├── EnergyGate.Common/               # общие настройки, перечисления и контракты
│   ├── EnergyGate.Clients.Common/       # общие сервисы и ViewModel клиентов
│   ├── EnergyGate.Clients.Common.Tests/ # тесты опроса, расчётов, дневных измерений и workflow
│   ├── EnergyGate.Clients.Common.Avalonia/ # Avalonia-специфичная часть клиентов
│   ├── EnergyGate.Core/                 # домен, доступ к данным, бизнес-логика
│   ├── EnergyGate.DeviceFactory/        # соединения, драйверы и опрос приборов
│   └── EFCore.MySql/                    # локальный EF Core provider для MySQL
├── docker/mysql/                        # локальная MySQL для разработки
└── Пояснительная_записка_Steampower.Wpf.md
```

В solution включено 13 проектов. Папка `Steampower.Settings` содержит настройки WPF и WebService, но не является отдельным проектом. WPF-клиент мониторинга `EnergyGate.Apps.Wpf` в текущий solution не входит; поддерживаемый WPF-клиент в нём — `Steampower.Wpf`. Имена проектов намеренно сохраняют существующее в репозитории написание `Domen` для доменной библиотеки.

## Конфигурация и безопасность

Проекты используют конфигурацию из JSON и переменных среды. Общие клиенты загружают `appsettings.json`, необязательный `appsettings.Local.json` и переменные среды; локальные файлы предназначены для разработки и не должны попадать в репозиторий. Для Steampower файлы WPF находятся в `src\apps\Steampower.Settings`, а файлы Avalonia в `src\apps\Steampower.Avalonia`. В Development оба читают показания из `askpe`. WPF работает с архивами `askpe` через порт 8088, Avalonia с архивами `askpe1` через порт 8089. Другие приложения имеют собственные конфигурационные файлы.

Основные разделы настроек:

- `AppOptions:Development` выбирает окружение для основной БД;
- `DbConnectionOptions:Development` и `DbConnectionOptions:Production` задают подключения к рабочей БД;
- `ArchiveDbOptions:Development` задает отдельное подключение к архивной БД в Development; в Production основой служит `DbConnectionOptions:Production`, дополненный параметрами `ArchiveDbOptions:Production`;
- Архив и результаты расчёта не кэшируются. Архив читается из БД.
- Текущая `tree_schema` хранится в памяти бизнес-слоя отдельно от периода. MySQL проверяет контрольную сумму всех полей перед повторным использованием. При изменении таблицы версия и строки читаются в одной транзакции. Расчёт получает собственные копии строк.
- `Common/Meters` хранит месячные данные в `LocalApplicationData/EnergyGate/meter-data.sqlite` на стороне бизнес-слоя. Ключ включает сервер, порт, базу, месяц и ID прибора. Direct и WebAPI могут использовать разные локальные файлы.
- `power_hourly` хранит средние значения за заполненные часы. Пропуски отличаются от нулей. В `energy_daily` сохраняются последнее показание перед месяцем, последние показания суток и записи в полночь с исходным временем. Начало суток восстанавливается по предыдущему показанию. Дневная расшифровка формируется из этих данных.
- Каждый запуск расчёта заново загружает месяц из MySQL одним снимком и перезаписывает обе таблицы SQLite в общей транзакции. После записи показаний сервис сразу переформировывает кэш затронутых приборов. Для Energy учитывается перенос показаний между месяцами. При сбое кэша подтверждение записи MySQL сохраняется.
- Отдельная дневная расшифровка может повторно использовать данные до 60 секунд. Ручной ввод читает исходные записи напрямую. Разные локальные файлы Direct и WebAPI обновляются независимо при следующем расчёте.
- `ConnectOptions` содержит настройки последовательных и TCP-подключений;
- `Data:Mode` выбирает способ доступа опроса к данным: `Direct` или `WebApi`;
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

Для локальной разработки используйте Docker MySQL из [инструкции](docker/mysql/README.md). Настройки production-сервера задаются отдельно от локальной среды; не подключайте локальную разработку к production без явной необходимости и разрешения. Значения по умолчанию и локальные конфигурационные файлы не являются безопасным хранилищем секретов: переопределяйте подключения и пароли через защищенную конфигурацию окружения.

В некоторых проверенных конфигурационных файлах репозитория заданы учётные данные, а регистрация EF Core включает `EnableSensitiveDataLogging()`. Считайте эти настройки только локальными: перед production-развёртыванием удалите секреты из конфигураций и отключите чувствительное логирование.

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
dotnet run --project src\apps\EnergyGate.Apps.Console\EnergyGate.Apps.Console.Client.csproj
dotnet test src\libs\EnergyGate.Clients.Common.Tests\EnergyGate.Clients.Common.Tests.csproj
```

WPF-клиент `Steampower.Wpf` предназначен для Windows. Для запуска Steampower необходимы корректные настройки БД и локальный PDF-шаблон схемы, описанный выше; доступность и конфигурация физических приборов дополнительно требуются для сценариев опроса. В solution есть тестовый проект `EnergyGate.Clients.Common.Tests`; для сборки отдельных приложений используйте соответствующий `.csproj`.

## Полезные документы

- [Пояснительная записка Steampower](Пояснительная_записка_Steampower.Wpf.md) — алгоритмы расчета, периоды, дневная расшифровка и особенности клиентов.
- [Единый план клиентского опроса и HTTP backend](EnergyGate.WebArchitecture.Plan.md) — текущее решение по границам опроса, статус gateway и общий порядок реализации WebAPI.
- [Локальный MySQL через Docker](docker/mysql/README.md) — запуск тестовой БД для разработки.
- [EnergyGate WebService через Docker и Nginx](docker/webservice/README.md) — запуск HTTP-сервиса за reverse proxy.
- [Steampower Avalonia](src/apps/Steampower.Avalonia/README.md) — заметки по отдельному Avalonia-клиенту.
