# Запуск Avalonia в Docker на Simply Linux с просмотром через VNC

Simply Linux выступает хостом, а приложение запускается в Linux-контейнере с виртуальным экраном Xvfb и VNC. Установите и запустите Docker Engine с поддержкой `docker compose`. Из корня репозитория сначала запустите MySQL:

```sh
docker compose -f docker/mysql/docker-compose.yml up -d
```

## Alpine

```sh
docker compose -f docker/avalonia/docker-compose.yml up --build
```

Подключитесь VNC Viewer к `127.0.0.1:5900`.

## ALT Linux P11

Образ основан на официальном `alt:p11`; он содержит .NET 10 SDK, Xvfb, Openbox и x11vnc. Для сборки и запуска используйте отдельный Compose-файл:

```sh
docker compose -f docker/avalonia/docker-compose.alt.yml up --build
```

Подключитесь VNC Viewer к `127.0.0.1:5901`. Контейнер использует glibc runtime `linux-x64`, в отличие от Alpine-образа с `linux-musl-x64`. При перезапуске контейнер удаляет оставшиеся файлы блокировки Xvfb, если сервер дисплея уже не отвечает.

Оба VNC-сервера настроены без пароля, поэтому порты опубликованы только на loopback; не меняйте адрес публикации на `0.0.0.0`. Для просмотра с другого компьютера используйте SSH-туннель, а не публикуйте VNC-порт в сеть. Если у пользователя нет доступа к Docker Engine, выполняйте команду `docker compose` через `sudo`.

Перед запуском убедитесь, что работает MySQL-контейнер из `docker/mysql`. Контейнеры Avalonia обращаются к основной и архивной БД через `host.docker.internal:3307`; `extra_hosts` в Compose обеспечивает этот адрес на Linux Docker Engine. Учётные данные берутся из локального `appsettings`. MySQL Compose публикует порт `3307` на всех интерфейсах хоста — ограничьте его firewall-ом, если Simply Linux доступен из недоверенной сети.

Исходники монтируются из репозитория, NuGet-кэш для каждого образа хранится в отдельном Docker volume. Для остановки нажмите `Ctrl+C` в окне с Compose. Для точек останова в Visual Studio выберите **Debug → Attach to Process**, тип подключения **Docker (Linux Container)**, найдите соответствующий контейнер (`energygate-avalonia-debug` для Alpine или `energygate-avalonia-alt-debug` для ALT) и подключитесь к процессу `Steampower.Avalonia`. VNC Viewer только отображает окно и передаёт ввод; сам по себе он не подключает отладчик.

