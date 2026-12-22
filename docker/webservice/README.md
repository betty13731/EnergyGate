# Запуск WebService

В Development доступны [Swagger UI](http://127.0.0.1:8088/swagger/index.html) и [схема OpenAPI](http://127.0.0.1:8088/swagger/v1/swagger.json). Для публикации документации нужны окружение ASP.NET Core `Development` и `AppOptions:Development=true`. Кнопка Execute отправляет реальные запросы к API.

При запуске клиента из сборки репозитория с `AppOptions:Development=true` и `Data:Mode=WebApi` шлюз проверяет `/api/health` на локальном порту `WebService:DevelopmentPort`. Для WPF это 8088 (архив askpe), для Avalonia 8089 (архив askpe1). Оба экземпляра используют один образ и разные проекты Compose. Порт и архив передаются через `ENERGYGATE_HTTP_PORT` и `ENERGYGATE_ARCHIVE_DATABASE`. При смене базы пересоздайте соответствующий сервис, поскольку работающий экземпляр клиент повторно использует. Если сервис недоступен, клиент вызывает Docker Compose в фоновом режиме и ждёт готовности перед первым запросом. Нужны работающий Docker Engine, Compose и запущенный MySQL Development. Повторный запуск использует готовый сервис. Закрытие клиента оставляет контейнеры работающими. Для обновления существующего образа используйте ручной запуск с пересборкой.

Direct, Production и явно заданный адрес другого сервиса не запускают Compose.

Режим задаётся в `src/apps/EnergyGate.WebService/appsettings.json`, поле `WebServiceLaunch:Mode`.

- `Docker` запускает Compose в Development. Запускатель берёт реквизиты обеих БД из `Steampower.Settings/appsettings.Local.json`. Переменные `ENERGYGATE_DB_USER`, `ENERGYGATE_DB_PASSWORD`, `ENERGYGATE_ARCHIVE_USER` и `ENERGYGATE_ARCHIVE_PASSWORD` имеют приоритет. При прямом запуске Compose задайте их через окружение или `.env`.
- `Console` запускает WebService в Production через `dotnet run`. WebService читает настройки обеих БД из локального файла `Steampower.Settings/appsettings.Local.json` при его наличии. Переменные окружения имеют приоритет.

Из корня репозитория запустите `./docker/webservice/start.ps1`.
По умолчанию Docker принимает HTTP на `127.0.0.1:8088`. Консольный режим использует `Urls` из настроек.

Для остановки Compose выполните `docker compose -f docker/webservice/compose.yml down`.
