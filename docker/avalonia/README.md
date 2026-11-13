# Запуск Avalonia в Alpine с просмотром через VNC

Из корня репозитория запустите:

```powershell
docker compose -f docker/avalonia/docker-compose.yml up --build
```

После запуска подключите установленный Windows VNC Viewer к `127.0.0.1:5900`. Сервер VNC не использует пароль, но порт Docker опубликован только на loopback; не меняйте адрес публикации на `0.0.0.0`.

Перед запуском убедитесь, что работает существующий контейнер MySQL из `docker/mysql`. Конфигурация направляет основную и архивную БД на `host.docker.internal:3307`, сохраняя учётные данные из локального `appsettings`.

Контейнер собирает и запускает клиент в конфигурации `Debug` с runtime `linux-musl-x64`. Исходники примонтированы из репозитория, а NuGet-кэш хранится в отдельном Docker volume. Чтобы остановить клиент, нажмите `Ctrl+C` в окне с Compose.

Для точек останова в Visual Studio выберите **Debug → Attach to Process**, тип подключения **Docker (Linux Container)**, найдите контейнер `energygate-avalonia-debug` и подключитесь к процессу `Steampower.Avalonia`. VNC Viewer только отображает окно и передаёт ввод; сам по себе он не подключает отладчик.
