# План улучшений EnergyGate

Дата последнего аудита: 2026-11-18

## Контекст проекта

Решение содержит несколько клиентов и общие библиотеки:

- `src/apps/EnergyGate.Apps.Avalonia` и `src/apps/EnergyGate.Apps.Avalonia12` — мониторинг устройств;
- `src/apps/Steampower.Wpf` и `src/apps/Steampower.Avalonia` — расчёт и отчёты Steampower;
- `src/libs/EnergyGate.DeviceFactory` — соединения, драйверы и опрос устройств;
- `src/libs/EnergyGate.Core` — доменная модель, EF Core, архив и расчёты;
- `src/libs/EnergyGate.Clients.Common` — ViewModel, DI и общие клиентские сервисы.

Сборка на момент аудита:

```text
dotnet build EnergyGate.sln --no-restore
Ошибок: 0
Предупреждений: много; последний полный запуск показал 305 предупреждений.
```

Тестовых проектов в решении не найдено.

## Реализовано

Текущая реализация опроса:

- [`ReliablePollService`](src/libs/EnergyGate.DeviceFactory/Services/ReliablePollService.cs)

Класс реализует `IPollService`, использует ожидаемые асинхронные операции и сейчас выбран в DI вместо старого `PollService`:

- `PeriodicTimer` для циклического опроса;
- `Task.WhenAll` для параллельного опроса портов;
- `SemaphoreSlim` для ограничения параллелизма;
- ожидание сохранения обновлённых точек;
- корректную передачу `CancellationToken`;
- изоляцию исключений отдельных портов с продолжением остальных опросов;
- сохранение обновлённых точек после завершения успешных опросов;
- проверку фактического соединения с основной БД через `IDeviceDataGateway.CheckDatabaseAvailabilityAsync` перед загрузкой конфигурации.

Старая реализация [`PollService`](src/libs/EnergyGate.DeviceFactory/Services/PollService.cs) оставлена в коде, но не регистрируется. Проверка доступности выполняется одним методом gateway: результат содержит сетевой статус и статус открытия соединения с БД. В Avalonia 12 ViewModel отправляет запрос через Messenger, а `DevicesProcessingService` отвечает результатом gateway.

## Осталось проверить опрос устройств

Хотя `ReliablePollService` выбран в DI и сборка проходит, runtime-поведение на реальных или тестовых `IVirtualPort` не подтверждено. Старый `PollService` содержит fire-and-forget и не ожидаемые async-операции:

- `Task.Factory.StartNew(async ...)`;
- `Task.Delay(...)` без `await`;
- `Parallel.ForEach(... async ...)`;
- `List.ForEach(async ...)`;
- блокирующий `CountdownEvent.Wait()`.

Проверить активную реализацию на тестовых `IVirtualPort`:

1. отмена циклического опроса;
2. ошибка одного порта;
3. пустой список портов;
4. сохранение обновлённых точек;
5. timered-опрос с `Energy` и с `Power`.

## Приоритет 2 — добавить тесты

Создать тестовый проект и покрыть:

- [`CalculationEngine`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/CalculationEngine.cs): дерево баланса, знаки, коэффициенты, округление;
- границы отчётного периода;
- пустые, дублирующиеся и неполные измерения;
- запись архива и откат транзакции;
- `ReliablePollService` с mock-портами и mock-gateway.

## Приоритет 3 — сделать пакетную запись атомарной

[`PointDataService.ExecuteBatchCommand`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Common/Services/PointDataService.cs) сейчас перехватывает ошибки отдельных команд и выполняет несколько `SaveChangesAsync`. Нужно:

- использовать одну транзакцию;
- сохранять пакет одним контролируемым вызовом;
- возвращать ошибки по командам или пробрасывать исключение;
- исключить состояние «частично записано, но вызов выглядит успешным».

## Приоритет 4 — разделить SteampowerBusinessService

[`SteampowerBusinessService`](src/libs/EnergyGate.Core/EnergyGate.Core.BusinessLogic/Steampower/Services/SteampowerBusinessService.cs) слишком велик и совмещает загрузку workspace, расчёты, архив, аудит, дневные данные и кэш. Разделить его на сервисы с узкими интерфейсами после появления тестов.

## Приоритет 5 — устранить предупреждения

В первую очередь проверить:

- `async void` в сервисах и ViewModel;
- `CS4014` в [`Steampower.Wpf/App.xaml.cs`](src/apps/Steampower.Wpf/App.xaml.cs);
- `AVLN3001` для [`CommonDialogWindow.axaml`](src/apps/Steampower.Avalonia/Views/Dialogs/CommonDialogWindow.axaml);
- nullable-предупреждения в драйверах и DTO;
- неиспользуемые поля.

## UI и Avalonia

В [`Steampower.Avalonia.csproj`](src/apps/Steampower.Avalonia/Steampower.Avalonia.csproj) compiled bindings отключены. Следует включить их и добавить корректные `x:DataType` в корни View.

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

- Перед дальнейшим изменением `ReliablePollService` покрывать тестами отмену и ошибки отдельных портов; runtime-проверка на реальных приборах пока не подтверждена.
- Не удалять старый `PollService`, пока новый вариант не прошёл сравнительную проверку.
- Не изменять `AMRViewModel` без отдельного запроса.
- Для дневной расшифровки сохранять правила из `AGENTS.md`: границы из `energy`, архивный профиль из суммы часовых `power`.
