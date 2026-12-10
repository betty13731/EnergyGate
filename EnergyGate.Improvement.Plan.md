# План улучшений EnergyGate

Исходный аудит: 2026-11-18

Актуализировано: 2026-12-07

Связанные решения и статусы HTTP-перехода ведутся в [едином плане клиентского опроса и HTTP backend](EnergyGate.WebArchitecture.Plan.md). Этот документ содержит остальные улучшения и тестовые задачи; не дублирует тамошний backlog.

## Контекст проекта

Решение содержит несколько клиентов и общие библиотеки:

- `src/apps/EnergyGate.Apps.Avalonia12` — мониторинг устройств;
- `src/apps/Steampower.Wpf` и `src/apps/Steampower.Avalonia` — расчёт и отчёты Steampower;
- `src/libs/EnergyGate.DeviceFactory` — соединения, драйверы и опрос устройств;
- `src/libs/EnergyGate.Core` — доменная модель, EF Core, архив и расчёты;
- `src/libs/EnergyGate.Clients.Common` — ViewModel, DI и общие клиентские сервисы.

Сборка на момент исходного аудита:

```text
dotnet build EnergyGate.sln --no-restore
Ошибок: 0
Предупреждений: много; последний полный запуск показал 305 предупреждений.
```

В solution включён проект `EnergyGate.Clients.Common.Tests` с тестами расписания и остановки опроса, gateway, обработки устройств, графиков, консольного polling, Steampower workflow, активного `PollService`, `CalculationEngine`, дневных измерений, записи `PointDataService` и архивных транзакций. Число предупреждений выше — исторический результат аудита, не текущая проверка.

## Реализовано и проверено

- Физический опрос проверен на приборе; это не подтверждает все режимы и сценарии ошибок.
- Через DI выбран `PollService`; он использует `IDeviceDataGateway`. `ReliablePollService` существует, но не зарегистрирован и не проверен как runtime-реализация.
- `IDataGateway` объединяет клиентский доступ; `DeviceData:Mode` выбирает `Direct` или явную WebApi-заглушку. `Direct` — режим по умолчанию; HTTP-запросы пока не реализованы.
- **Этап 2 Web-плана реализован:** драйверы формируют JSON-параметры команд, Direct-адаптер отображает их на существующий `DbCommandContext`, ответ подтверждает обработку пакета. Подробные границы и ограничения зафиксированы в [едином Web-плане](EnergyGate.WebArchitecture.Plan.md).
- Проверка доступности БД выполняется через `IDataGateway`: polling запрашивает основную БД, Steampower — обе; запрос Avalonia 12 проходит через `DevicesProcessingService`.

## Принятые решения и исключённое из текущего объёма

- Физический опрос, расписание, подключения и протоколы остаются в клиенте. Перенос опроса в WebService не планируется.
- Повторная отправка пакетов и дедупликация по `BatchId` не нужны; автоматический retry и скрытый fallback с WebAPI на Direct не добавлять.
- Этап 2 принят как реализованный без общей транзакции. Частичная запись — задокументированное ограничение, а ACK подтверждает обработку пакета, не успешную фиксацию каждой команды. Атомаризация записи не входит в текущий Web-план; возвращаться к ней только при отдельном требовании all-or-nothing.
- `ReliablePollService` не является выбранной реализацией. Не считать его текущим путём опроса и не переключать DI без отдельного решения и проверки.

## Осталось проверить опрос устройств

- Полные сценарии Direct не завершены. Физическая проверка на приборе уже выполнена; основные сценарии активного `PollService` покрыты тестами ниже.
- Добавлять/уточнять тесты в существующем `EnergyGate.Clients.Common.Tests`, а не создавать второй тестовый проект без необходимости.

## Тесты бизнес-логики и опроса

В существующем тестовом проекте покрыты:

- [`CalculationEngine`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/CalculationEngine.cs): дерево баланса, знаки, коэффициенты, округление;
- границы отчётного периода, включая високосный месяц и исключающую верхнюю дату запросов;
- пустые наборы показаний, усреднение дублирующихся почасовых `Power`-значений и пропуск неполного `Energy` без начального показания;
- `PointDataService.ExecuteBatchCommand` сохраняет `Energy` и `Power` через SQLite;
- `ArchiveDataService` сохраняет заголовок и строки архивного дерева; при ошибке дочерней строки транзакция откатывает заголовок и ранее сохранённую строку;
- `SteampowerWorkspaceService` загружает текущую структуру, получает показания и сохраняет workspace в кэш;
- `SteampowerPeriodPrecheckService` объединяет факт архива в БД с состоянием кэша периода и сохраняет TTL дневного кэша;
- `SteampowerInputService` сопоставляет ручной ввод командой обновления `Power`/`Energy`, передаёт значения и cancellation token; неподдерживаемый тип отклоняется без записи;
- активный `PollService` с подставными портами и gateway: отмена, ошибка одного порта, пустой список, сохранение успешных точек и timered-опрос `Energy`/`Power`.

В `EnergyGate.Clients.Common.Tests` сейчас 51 тест. Последняя проверка 2026-12-07: полная сборка `EnergyGate.sln` успешна, тесты — 51/51. Более ранние отметки 50/50 ниже относятся к состоянию набора на момент тех проверок; runtime-проверка UI в эту сборку не входит.

## Отложено — атомарность пакетной записи

[`PointDataService.ExecuteBatchCommand`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Common/Services/PointDataService.cs) выполняет несколько сохранений и логирует ошибки команд; общая транзакция не используется. Это соответствует текущему решению Web-плана: этап 2 реализован с явно задокументированным ограничением частичной записи.

Не включать общую транзакцию в текущий backlog WebAPI. Возвращаться к ней только если появится отдельное требование гарантировать «всё или ничего»; тогда пересмотреть поведение ACK и ошибок вместе с критериями API.

## Отдельное улучшение — декомпозиция SteampowerBusinessService

**Частично выполнено:** клиентские операции устройств, Steampower и проверки БД сведены под [`IDataGateway`](src/libs/EnergyGate.Clients.Common/Abstractions/Interfaces/IDataGateway.cs). Проверка БД удалена из `IVirtualPortService`, `IArchiveDataService` и `ISteampowerBusinessService`; единая Direct-реализация поддерживает область `Primary` для опроса и `All` для Steampower. Операции портов по-прежнему используют общий `IVirtualPortService`.

**Первая часть декомпозиции выполнена:** загрузка и пересчёт workspace (кэш, выбор текущей/архивной структуры, аудит изменений архива и сохранение нового снимка) перенесены в `ISteampowerWorkspaceService` / `SteampowerWorkspaceService`. [`SteampowerBusinessService`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/Facade/SteampowerBusinessService.cs) сохранён как фасад с прежним `ISteampowerBusinessService`; формат записей кэша не изменён, а тип записи больше не вложен в фасад. Добавлен тест текущей структуры и прохождения через DI.

**Проверка периода также вынесена:** `ISteampowerPeriodPrecheckService` / `SteampowerPeriodPrecheckService` отдельно собирает состояние архива и кэшей, сохраняя параллельные запросы и минутный TTL дневных измерений. Тест проверяет архивное состояние, наличие кэшированных данных и TTL.

**Ручной ввод вынесен:** `ISteampowerInputService` / `SteampowerInputService` преобразует ввод в `UpdatePower` или `UpdateEnergy` и передаёт команду в `IPointDataService`. Фасад больше не зависит от `IPointDataService`; тесты проверяют обе команды, передачу параметров и cancellation token, а также отказ для неподдерживаемого типа.

Публичный `ISteampowerBusinessService` сохранён как фасад для клиентов и gateway. Внутренние сценарии workspace, проверки периода и ручного ввода делегируются профильным сервисам; фасад не должен повторно забирать их реализацию.

**Код-ревью Steampower (overhead/дублирование/структура) — пункт 1 исправлен:** имена категорий кэша workspace были разбросаны как строковые литералы по 4 файлам (`SteampowerWorkspaceService`, `SteampowerPeriodPrecheckService`, `SteampowerArchiveSnapshotService`, `SteampowerCalculationAuditService`) и версии разошлись (`-v5`/`-v2` в основном пути загрузки против `-v4`/`-v1` в precheck/snapshot/audit) — из-за чего `PrecheckPeriodAsync` не видел кэш, реально записанный `LoadWorkspaceDataAsync`, а `ClearPeriodCalculationCacheAsync`/`DeleteArchiveTreeAsync` не удаляли актуальный `-v5` кэш. Исправлено централизацией имён в [`SteampowerCacheKeys`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/Cache/SteampowerCacheKeys.cs) (методы `CurrentTreeWorkspace`/`ArchivedWorkspace`/`CalculatedWorkspace`/`DailyMeasurements`/`PointStateAudit`) — все вызывающие файлы переведены на единую версию `-v5`/`-v2`. Полная сборка и тесты (50/50) пройдены.

На момент первичного ревью оставались пункты 2–4; их последующие исправления и решения зафиксированы ниже. Фасад не удалялся: он сохраняет публичную границу Direct/WebAPI gateway.

**Пункт 2 исправлен:** `SteampowerWorkspaceCacheEntry` объявлен был как `internal sealed record`, что нарушало правило проекта «Do not declare Steampower types sealed». Модификатор `sealed` убран. Сборка и тесты (50/50) пройдены.

**Пункт 3 исправлен:** `IsDatabaseException` (дублировался в `SteampowerWorkspaceService` и `SteampowerDailyMeasurementService`) и `FormatAuditValue` (дублировался в `SteampowerCalculationAuditService` и `SteampowerArchiveComparisonService`) вынесены в общие классы [`SteampowerDatabaseExceptionHelper`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/Helpers/SteampowerDatabaseExceptionHelper.cs) и [`SteampowerAuditValueFormatter`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/Helpers/SteampowerAuditValueFormatter.cs). Повторяющаяся лямбда почасовой агрегации мощности (`SteampowerWorkspaceDataService` — decimal, `SteampowerDailyMeasurementService` — double) вынесена в методы `AggregateHourlyAverageSum`/`AggregateHourlyAverageSumAsDecimal` класса `SteampowerPowerReadingsAggregator` без изменения числового типа каждого вызова. Сборка и тесты (50/50) пройдены.

**Пункт 4 исправлен:** `GetStoredAuditValues` и `GetAuditValues` в [`SteampowerArchiveComparisonService.cs`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/Workspace/SteampowerArchiveComparisonService.cs) объединены в один метод `GetAuditValues(node, asStoredSnapshot)` с общим деревом ветвления; различия (PowerProfile/ApC baseline vs пересчитанные значения, Ap в SppTemplate, источник BalanceTotal) сохранены через параметр `asStoredSnapshot`, поведение вызывающих мест (`CaptureAuditValues`, `HasArchiveCalculationChanges`, `ComparePointPeriodMeasurements`, `CompareRecalculatedValues`) не изменилось. Сборка и тесты (50/50) пройдены.

Ревью Steampower (overhead/дублирование/структура) по пунктам 1–4 завершено. Декомпозиция `SteampowerWorkspaceDataService` анализировалась по матрице вызовов и признана нецелесообразной: почти каждый потребитель использует и загрузку данных, и чистую логику. Фасад `SteampowerBusinessService` сохранён как архитектурная граница между Direct/WebAPI и клиентами; его внутренняя реализация делегирует отдельным сервисам.

По запросу «декомпозиция `SteampowerWorkspaceDataService`?» проведён анализ матрицы использования методов 5 потребителями — почти каждый использует методы и I/O-загрузки, и чистой логики одновременно, поэтому разделение интерфейса не снизило бы связность. Декомпозиция не выполнена намеренно.

По запросу «целесообразность фасада `SteampowerBusinessService`?» подтверждено: фасад — реальная архитектурная граница между `DirectDataGateway` и `WebApiDataGatewayStub` (точка `IDataGateway.Steampower`), используется клиентами и `SteampowerCalculationWorkflowService`. Позднее его внутренняя реализация упрощена: операции делегируются workspace, precheck, input, audit, daily measurement и archive services; публичный интерфейс сохранён.

**Структурная реорганизация по запросу «очень много сервисов»:** 23 файла `Steampower/Services` + 14 файлов `Steampower/Abstractions` + 8 файлов клиентского `Clients.Common/Services/Steampower` лежали плоскими списками без группировки. Без изменения пространств имён и поведения файлы физически разложены по подпапкам по зоне ответственности:
- `Services/Cache`, `Services/DataAccess`, `Services/Helpers`, `Services/Workspace`, `Services/Measurement`, `Services/Audit`, `Services/Facade` (и зеркально в `Abstractions`);
- клиентский слой — `Services/Steampower/Facade`, `Workflow`, `UI`, `Export`, `Mapping`.

Число сервисов не сокращалось (предыдущая декомпозиция признана обоснованной), изменена только навигационная структура. Дополнительно регистрация в `ConfigureSteampowerServices` сгруппирована по тем же зонам ответственности с комментариями. Полная сборка и тесты (50/50) пройдены.

**Серверные DI-регистрации вынесены из клиентской библиотеки:** `EnergyGate.Core.BusinessLogic.Extensions.EnergyGateServiceCollectionExtensions` предоставляет `AddEnergyGateCoreServices`, `AddEnergyGateDataServices`, `AddEnergyGateAutoMapper` и `AddEnergyGateSteampowerServices`. Расширения `Clients.Common` используют Core-регистрации и отдельно сохраняют клиентские gateway, polling, UI, Messenger и workflow. Тест проверяет отсутствие типов `Clients.Common` и `DeviceFactory` в backend-регистрациях; после этой правки полная сборка и тесты прошли (51/51). WebApi/WebService пока не созданы.

**Workflow Steampower:** варианты структуры создаются один раз из результата precheck и не пересобираются при включении удаления архива/кэша; в этом случае выбор принудительно остаётся на `CurrentTree`. WPF и Avalonia используют общие ViewModel и клиентские workflow-сервисы, а UI-диалоги/печать остаются платформенными. Изменения workflow-диалога входят в сборку 2026-12-07 и не ломают 51 тест; отдельная визуальная/runtime-проверка окна не выполнялась.

## Поддержка качества сборки

В первую очередь проверить:

- `async void` в сервисах и ViewModel;
- перепроверить предупреждения `CS4014` в [`Steampower.Wpf/App.xaml.cs`](src/apps/Steampower.Wpf/App.xaml.cs) и `AVLN3001` для [`CommonDialogWindow.axaml`](src/apps/Steampower.Avalonia/Views/Dialogs/CommonDialogWindow.axaml) по актуальной сборке — коды взяты из аудита 2026-11-18;
- nullable-предупреждения в драйверах и DTO;
- неиспользуемые поля.

## UI и Avalonia

Уже реализованы общие диалоги WPF/Avalonia: после выбора удаления архива и кэша отдельное подтверждение не запрашивается; варианты структуры задаются один раз при создании ViewModel и не перестраиваются при переключении удаления, которое переводит выбор на `CurrentTree`. Параметры размеров общих диалогов применяются обоими клиентами; редактор узла шаблона в WPF поддерживает вертикальную прокрутку.

В [`Steampower.Avalonia.csproj`](src/apps/Steampower.Avalonia/Steampower.Avalonia.csproj) compiled bindings по-прежнему отключены (`AvaloniaUseCompiledBindingsByDefault=false`). Включить их и добавить корректные `x:DataType` в корни View после проверки совместимости всех разметок.

Дополнительно:

- добавить `AutomationProperties.Name` для кнопок только с иконками;
- не перезаписывать пользовательский выбор при смене вкладки;
- виртуализировать предпросмотр больших отчётов;
- обработать исключения drag-and-drop.

## Безопасность и переносимость

- Убрать пароли из `appsettings.json` и значений по умолчанию в options-классах.
- Не использовать `sslmode=Disabled` для рабочих подключений к БД.
- Проверить жёсткий `PlatformTarget=x64`; оставить его только для проектов с реальной зависимостью от native-библиотек.
- Централизовать EF Core keys/indexes в Fluent-конфигурациях и проверить конфликт `[Keyless]` с `HasKey`.

## Правила продолжения работы

- Текущий DI использует `PollService`; перед переключением на `ReliablePollService` покрыть кандидата тестами отмены и ошибок отдельных портов и сравнить поведение.
- Физический опрос проверен на приборе, но это не заменяет тестирование циклических/таймерных сценариев и ошибок.
- Не изменять `AMRViewModel` без отдельного запроса.
- Для дневной расшифровки сохранять правила из `AGENTS.md`: границы из `energy`, архивный профиль из суммы часовых `power`.
