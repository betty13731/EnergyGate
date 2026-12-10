# EnergyGate WebService в Docker

WebService запускается в контейнере, а Nginx принимает HTTP-запросы на порту `8088` на всех интерфейсах и передаёт их WebService. Настройки подключения к локальной MySQL передаются серверу через `.env`.

Скопируйте `.env.example` в `.env`, укажите пароль пользователя MySQL из `docker/mysql/docker-compose.yml`, затем из корня репозитория выполните:

```powershell
docker compose -f docker/webservice/compose.yml up --build -d
```

Проверка endpoint-ов через Nginx:

```powershell
Invoke-RestMethod http://localhost:8088/api/health
Invoke-WebRequest http://localhost:8088/api/database/availability
```

Остановить контейнеры:

```powershell
docker compose -f docker/webservice/compose.yml down
```
