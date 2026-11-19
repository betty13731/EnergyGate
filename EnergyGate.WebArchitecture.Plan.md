# План перехода EnergyGate на Avalonia Client 12 и HTTP backend

> **Актуальное решение по опросу приборов:** физический опрос остаётся в клиенте, а доступ к бизнес-слою переключается между прямым вызовом и WebAPI через gateway. План реализации и его этапы находятся в [EnergyGate.DevicePolling.WebApi.Plan.md](EnergyGate.DevicePolling.WebApi.Plan.md). Старые указания этого документа о переносе опроса на сервер и обязательном отказе клиента от прямого режима не являются актуальным решением.

> **Выполнено:** исходники `EnergyGate.Core.BusinessLogic` физически сгруппированы в `Common`, `Polling` и `Steampower`; публичные namespace сохранены. Перечисления EnergyGate централизованы в `EnergyGate.Common/Enums/Enums.cs`. Это внутренняя организация кода, не реализация HTTP backend. Состояние gateway опроса описано в плане переключаемого доступа.

## Цель

Разделить графический клиент `EnergyGate.Apps.Avalonia12` и бизнес-логику через HTTP. Avalonia-клиент должен работать с сервером без прямого подключения к MySQL, а серверная часть должна запускаться как консольное приложение.

## Целевая схема

```text
EnergyGate.Apps.Avalonia12.Client
        │
        │ HTTP/JSON
        ▼
EnergyGate.WebService
        │
        │ hosts EnergyGate.WebApi
        ▼
EnergyGate.Core.BusinessLogic
        │
        ▼
MySQL / устройства / архив
```

## 1. Общие HTTP-контракты

Создать проект:

```text
src/libs/EnergyGate.Web.Contracts
```

В проект вынести DTO для HTTP:

- порты и их доступность;
- координаты портов;
- доступность базы данных;
- счётчики портов;
- операции расчётов Steampower;
- модели запросов на изменение данных;
- единый формат ошибок API.

Контрактный проект не должен зависеть от Avalonia, WPF, Entity Framework или конкретного хранилища.

## 2. Web API библиотека и консольный сервер

Создать библиотеку API:

```text
src/libs/EnergyGate.WebApi
```

Библиотека должна содержать:

- ASP.NET Core endpoints/controllers или minimal API-маршруты;
- регистрацию endpoint-ов и middleware через extension-методы;
- обработку HTTP-ошибок;
- валидацию входных DTO;
- ссылки на `EnergyGate.Web.Contracts` и бизнес-логику.

Библиотека не должна содержать `Main` и не должна самостоятельно запускать HTTP-сервер.

Создать исполняемый хост:

```text
src/apps/EnergyGate.WebService
```

Хост должен использовать `Microsoft.NET.Sdk.Web`, ссылаться на `EnergyGate.WebApi` и запускаться из консоли.

Хост должен:

- загружать `appsettings.json`, `appsettings.Local.json` и переменные окружения;
- регистрировать существующую бизнес-логику через DI;
- подключать Web API библиотеку;
- задавать URL и порт HTTP-сервера;
- работать с базой данных только на сервере;
- корректно обрабатывать `Ctrl+C` и завершение процесса;
- вести журнал запуска, остановки и ошибок.

Границы ответственности:

```text
EnergyGate.WebApi      — библиотека HTTP endpoint-ов и API-конфигурации
EnergyGate.WebService  — исполняемый процесс, конфигурация и запуск сервера
```

## 3. Основные HTTP endpoints

```text
GET    /api/health
GET    /api/database/availability
GET    /api/ports
GET    /api/ports/availability
GET    /api/ports/{id}/counters
PUT    /api/ports/{id}/coordinates
DELETE /api/ports/{id}/coordinates
```

Для операций Steampower:

```text
POST /api/steampower/archive/precheck
POST /api/steampower/workspace/load
POST /api/steampower/archive/save
GET  /api/steampower/daily-measurements
POST /api/steampower/input
```

Ошибки возвращать в едином формате:

```json
{
  "code": "database_unavailable",
  "message": "Описание ошибки",
  "traceId": "..."
}
```

## 4. HTTP-клиент для Avalonia

Добавить общий клиентский сервис, реализующий существующий интерфейс:

```csharp
HttpSteampowerClientService : ISteampowerClientService
```

Сервис должен:

- использовать `HttpClient`;
- сериализовать DTO через `System.Net.Http.Json`;
- поддерживать `CancellationToken`;
- обрабатывать таймауты и HTTP-ошибки;
- преобразовывать ответы API в модели, используемые ViewModel.

Потоковую проверку доступности портов сначала реализовать как обычный JSON-массив. NDJSON или Server-Sent Events добавлять только при подтверждённой необходимости.

## 5. Подключение `EnergyGate.Apps.Avalonia12`

В конфигурацию добавить:

```json
{
  "Backend": {
    "Mode": "Http"
  },
  "WebService": {
    "BaseUrl": "http://127.0.0.1:5080",
    "TimeoutSeconds": 30
  }
}
```

В `App.axaml.cs`:

- зарегистрировать `HttpClient`;
- зарегистрировать `HttpSteampowerClientService` как `ISteampowerClientService`;
- убрать прямую регистрацию бизнес-сервисов и DbContext в HTTP-режиме;
- оставить регистрацию ViewModel и UI-сервисов;
- при необходимости сохранить режим `Direct` для локальной диагностики.

В режиме `Http` клиент не должен знать параметры подключения к MySQL и не должен открывать соединения с базой данных.

## 6. Карта портов

Карта Avalonia должна получать данные через API:

```text
GET /api/ports
GET /api/ports/availability
PUT /api/ports/{id}/coordinates
```

Сценарий работы:

1. выбрать порт;
2. щёлкнуть по точке карты;
3. показать предварительный маркер;
4. нажать «Сохранить координаты»;
5. отправить `PUT` в WebService;
6. обновить отображение порта.

Координаты не сохранять автоматически по клику на карте.

## 7. Конфигурация и безопасность

Настройки сервера:

- HTTP URL и порт;
- параметры подключения к базе данных;
- параметры архивной базы;
- логирование;
- CORS;
- таймауты;
- ключ или bearer-токен API.

Пароли базы данных хранить только на сервере. На первом этапе добавить простой API key или bearer token, затем при необходимости перейти на полноценную аутентификацию.

Сервер должен валидировать входные DTO, особенно координаты, идентификаторы портов и параметры расчётов.

## 8. Обновление solution

Добавить в `EnergyGate.sln`:

```text
EnergyGate.Web.Contracts
EnergyGate.WebApi
EnergyGate.WebService
```

## 9. Порядок реализации

1. Создать и собрать `EnergyGate.Web.Contracts`.
2. Создать библиотеку `EnergyGate.WebApi` и реализовать регистрацию API.
3. Создать `EnergyGate.WebService`, подключить Web API и зарегистрировать бизнес-логику.
4. Реализовать `/api/health`, `/api/database/availability` и `/api/ports`.
5. Реализовать изменение и очистку координат портов.
6. Добавить HTTP-клиент, реализующий `ISteampowerClientService`.
7. Переключить `EnergyGate.Apps.Avalonia12` на HTTP-режим.
8. Подключить карту портов к HTTP-сервису.
9. Добавить endpoints расчётов Steampower по мере переноса ViewModel.
10. Добавить API key/bearer token и ограничения CORS.
11. Обновить документацию запуска и конфигурации.

## 10. Проверка результата

Проверить последовательно:

1. сборку контрактного проекта;
2. запуск WebService из консоли;
3. ответ `GET /api/health`;
4. получение портов через HTTP;
5. сохранение и очистку координат;
6. запуск Avalonia-клиента без MySQL на клиентской машине;
7. переключение карты и отображение доступности портов;
8. сохранение координат только отдельной подтверждаемой командой;
9. корректное завершение WebService через `Ctrl+C`;
10. итоговую сборку `EnergyGate.sln`.

Успехом считается работающая связка `Avalonia Client 12 → HTTP → WebService → BusinessLogic` и отсутствие прямого доступа Avalonia-клиента к базе данных в HTTP-режиме.

## Архитектурное уточнение: границы модулей

### Рекомендуемый первый этап: модульный монолит

На первом этапе `EnergyGate.WebService` должен быть одним исполняемым backend-процессом. Внутри него выделяются два bounded context:

```text
EnergyGate.WebService
├── Metering
│   ├── порты и устройства
│   ├── доступность в сети
│   ├── опрос счётчиков
│   ├── текущие Energy и Power
│   └── счётчики и измерения
└── Steampower
    ├── архивные профили
    ├── шаблоны расчётов
    ├── баланс и распределение энергии
    ├── дневные расчёты
    └── отчёты
```

Такой вариант сохраняет один процесс и единый API, но не смешивает правила предметных областей. Позже каждый модуль можно вынести в отдельный микросервис.

### Клиенты

```text
EnergyGate.Apps.Avalonia12.Client
    └── общий API Metering: порты, доступность, Energy, Power, счётчики

Steampower.Avalonia / Steampower.Wpf
    ├── общий API Metering
    └── API Steampower: архивы, расчёты, распределение и отчёты
```

Оба GUI-клиента используют общие endpoint-ы портов, счётчиков, `Energy` и `Power`. Endpoint-ы архивов и расчётов доступны только Steampower-клиенту.

### Распределение API

Общие endpoint-ы принадлежат модулю `Metering`:

```text
/api/ports
/api/ports/{id}
/api/ports/availability
/api/ports/{id}/counters
/api/measurements/energy
/api/measurements/power
```

Эти endpoint-ы могут использовать оба GUI-клиента. `EnergyGate.Apps.Avalonia12.Client` использует их для опроса и отображения счётчиков. Steampower использует их для получения текущих показаний и состояния портов.

Endpoint-ы Steampower должны быть отдельной группой:

```text
/api/steampower/archive
/api/steampower/archive/precheck
/api/steampower/workspace
/api/steampower/calculations
/api/steampower/daily-measurements
/api/steampower/reports
```

Эта группа не должна попадать в контракт или навигацию клиента опроса счётчиков.

### Разделение контрактов

В `EnergyGate.Web.Contracts` разделить DTO по модулям:

```text
Common       — ошибки, health, paging, идентификаторы и общие типы
Metering     — порты, доступность, счётчики, Energy, Power
Steampower   — архивы, расчёты, шаблоны, распределение и отчёты
```

Avalonia Client 12 подключает только `Common` и `Metering`. Steampower-клиент подключает все необходимые контракты.

### Владение данными

Модуль `Metering` владеет портами, устройствами, доступностью и текущими измерениями. Модуль `Steampower` владеет архивами, расчётными структурами и результатами баланса. Даже при использовании одной физической MySQL-базы модули должны иметь отдельные DbContext, репозитории и правила доступа.

Steampower не должен читать таблицы Metering напрямую. Для текущих данных он использует интерфейс Metering или его API. При последующем выделении микросервисов обмен измерениями можно перевести на события `MeasurementRecorded` и `PortAvailabilityChanged`.

Граница владения данными:

```text
Metering Service
    владеет портами, сетевой доступностью, опросом, Energy, Power и измерениями

Steampower Service
    владеет архивами, шаблонами, расчётными структурами, балансами и отчётами
```

Сервисы не должны изменять таблицы друг друга. Если на переходном этапе используется одна MySQL-база, разделение обеспечивается на уровне DbContext, репозиториев и публичных application service. В целевой микросервисной схеме у каждого сервиса должна быть собственная схема или база данных.

### Путь к настоящим микросервисам

Если нагрузка или независимое развертывание потребуют разделения, целевая схема будет такой:

```text
EnergyGate.Avalonia.Client12 ─┐
                              ├── WebService / API Gateway ── Metering Service
Steampower Client ────────────┘                         └── Steampower Service
```

В этой схеме:

- `WebService` — внешний HTTP фасад, маршрутизация, авторизация, health checks и единый формат ошибок;
- `Metering Service` — сервис опроса и текущих показаний;
- `Steampower Service` — сервис архивов и расчётов;
- `EnergyGate.Avalonia.Client12` — GUI опроса счётчиков;
- `Steampower Client` — GUI баланса и распределения энергии.

На текущем этапе `Metering Service` и `Steampower Service` можно реализовать как два модуля внутри одного процесса `EnergyGate.WebService`. Контракты, интерфейсы и владение данными уже должны соответствовать будущим границам. Отдельные процессы вводить после появления требований к независимому масштабированию, отказоустойчивости или раздельному развертыванию.
