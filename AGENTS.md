# EnergyGate

- Перед выводом об отсутствии секции БД проверять соответствующий вложенный ключ в Steampower.Settings/appsettings.Local.json без вывода реквизитов.

Be concise and direct. No flattery, filler or emoji. Challenge false premises. Verify facts and results, never invent them.

## Workflow

- Before editing, read affected files and callers. State assumptions, plan and success criteria. For nontrivial changes, compare viable options and number steps with checks.
- Resolve doubts via code or CLI. Ask before materially ambiguous or conflicting changes, changes to known critical/versioned components or migrations, or when credentials or production access are missing. Avoid repeated questions and proceed on trivial reversible tasks.
- Match project style and established patterns. Make the smallest complete fix. Avoid unrelated edits, speculative abstractions and impossible error cases. Remove only dead code you create. Report existing dead code.
- Prefer CLI. Where practical, write verification first. Reproduce bugs with failing tests, benchmark optimizations and preserve public APIs during refactors. Compare UI screenshots before and after and describe differences.
- Iterate with focused tests. Run full tests, lint and type checks where available. Read full errors and traces, fix root causes without weakening tests. Report verification gaps.
- After two failed fixes for one issue, stop, summarize findings and request a fresh session with a clearer prompt.
- Commits need a descriptive subject under 72 characters and a body explaining why. Omit Claude co-author attribution unless requested.

## Subagents

- Handle small tasks directly. Delegate extensive exploration or independent work only when the benefit justifies extra tokens. Send focused context, request concise findings and avoid duplicate work.
- For delegated work, select the lowest suitable available model and effort. Use gpt-6-luna (low) for simple searches, gpt-6.1-terra (medium) for routine analysis and UI, gpt-6.2-sol (high) for complex cross-project debugging, gpt-6.3-astra (high) only for exceptionally difficult architecture or unresolved issues. If unavailable, use the inherited model.

## Avalonia
- Before Avalonia work, read `agent-kit/avalonia/AGENTS.md` and the matching file in `agent-kit/avalonia/skills/` for the repo-specific workflow and version caveats.
- Before Avalonia changes, consult the official [Avalonia Build MCP](https://docs.avaloniaui.net/tools/ai-tools/build-mcp) for current framework guidance and version-specific APIs.
- Avalonia is not WPF: use `.axaml`, Avalonia properties and selectors; do not assume WPF dependency properties, `Style.Triggers`, or control behavior carry over.
- Prefer compiled bindings and declare an accurate `x:DataType` on view roots; keep bindings aligned with the actual ViewModel types.
- Keep business logic in platform-independent ViewModels/services. Code-behind should be limited to view-specific interaction that cannot be expressed through bindings or commands.
- Use Avalonia's UI-thread APIs (`Dispatcher.UIThread.InvokeAsync` / `Post`) for dispatcher work; avoid WPF dispatcher APIs in Avalonia code.
- Use `avares://` for Avalonia assets and check package/project requirements before using controls that are not part of the core framework.
- In this dual-client repository, keep platform-specific views and UI services in their client projects; put reusable behavior in `EnergyGate.Clients.Common` only when it has no WPF/Avalonia dependency.

## Project Learnings

After mistakes or user corrections, add or tighten one concrete rule here before ending the session. Prune obsolete rules.

- Always read `AGENTS.md` before starting repository work and verify the final solution build before reporting completion.
- Для VNC в Simply Linux запускать рабочий стол XFCE, а не Avalonia-клиент, если пользователь явно не просит приложение.
- Do not modify `AMRViewModel` unless the user explicitly requests it.
- Do not declare Steampower types `sealed`.
- Для дневной расшифровки начало и конец брать только из `energy`, счётчик считать их разностью, а архивный профиль — только суммой часовых значений `power`.
- Дневная расшифровка Steampower должна содержать все расчётные и справочные колонки основной таблицы приборов, пересчитанные для одних суток.
- В дневной расшифровке не выводить идентификаторы и справочные поля прибора: ID, CA, Name, КП и ComPort.
- В заголовке колонки «Расчёт» дневной расшифровки показывать итог выбранного периода: сумму архивного профиля для Power или разность граничных показаний Energy.
- Использовать шаблоны проектирования программного обеспечения (software design patterns), принятые в программировании.
- По возможности писать платформо-независимый код; в GUI сводить code-behind UserControl к минимуму, предпочитая разметку, команды и ViewModel.
- Регистрировать Messenger-обработчики в сервисе, владеющем операцией, а не в ViewModel конкретной страницы.
- Для MOXA1 сохранять действующую cookie `ChallID` при повторной авторизации и проверять ответ устройства, а не только наличие нового заголовка `Set-Cookie`.
- Для MOXA2 сохранять cookie при повторной авторизации: отсутствующую `MoxaPass` добавлять в контейнер, существующую обновлять по значению.
- Проверку доступности баз перед расчётом Steampower выполнять один раз; не запускать повторные попытки, а при недоступности любой базы прекращать расчёт.
- Для Steampower сохранять корректировку текущего месяца через ReportPeriod.Resolve, синхронизировать дату и вариант в UI и проверять завершённость периода до запуска расчёта в Direct и WebAPI.
- Инициализацию опроса запускать один раз при старте; после неудачи ждать явного нажатия «Принудительно загрузить порты», без автоматических повторов.
- Запрещать смену режима опроса во время инициализации портов и отражать это в состоянии UI.
- Для Avalonia smoke-запусков не считать подмену `LOCALAPPDATA` изоляцией `Environment.SpecialFolder.LocalApplicationData`; проверять фактический путь кэша до запуска или не запускать приложение, если старт очищает пользовательские данные.
- Для Avalonia Build MCP проверять каталог инструментов; в этом репозитории конфигурация MCP находится в корневом `.mcp.json`, а семейство `mcp_avalonia_docs_*` может быть уже подключено, даже если `web_fetch` страницы документации заблокирован.
- На текущем этапе все клиенты WebAPI работают с правами администратора EnergyGate без входа через LDAP. Требования к входу для будущего клиента определять отдельно.
- В `POST /api/device-polling/batches` передавать команды строковыми именами единого `DbCommandType`, сохраняя список разрешённых команд, проверку пакета и формат подтверждения.
- Для проверок Steampower использовать только Development. В тестах WebAPI создавать сервер через DevelopmentTestApi.CreateBuilder(), регистрировать подмены после AddEnergyGateCoreServices и проверять экземпляр обработчика записи до первого запроса.
- При замене тестового файла сохранять уникальные интеграционные сценарии СУБД; переносить их в новый тест, если исходный файл заменяется.
- Для записей Steampower проверять данные на сервере до записи и подтверждать сохранение клиенту после фиксации в БД.
- Для изменения заголовка архива учитывать глобальный NoTracking. Проверять защиту повторным чтением из БД после смены статуса в GUI.
- В Steampower сохранять показание по строке завершённого редактирования, независимо от выделения после Tab. Для ручных точек `Auto = w` в режиме Energy доступны «Начало» и «Конец». Заголовки показывают даты записи в 23:56:00 последнего дня предыдущего месяца и отчётного дня соответственно. В режиме Power доступно только «Показание» на 1-е, 11-е или 21-е число в 00:00:00. Менять модель только после подтверждения записи в БД.
- Для WebAPI переиспользовать контракты и профили AutoMapper бизнес-слоя. Отдельные DTO оставлять для отличающихся HTTP-форматов в существующих проектах.
- Длительную операцию Steampower реализовывать изменением существующего workflow и его контрактов, без отдельного слоя сервисов.
- В визуальном дереве Steampower выводить ID/CA точек в формате ID/адрес. Использовать компактную колонку «Содержание» с подсказкой полного названия. Выводить ID/CA точек и код 1С в отдельных колонках, оставляя в «Содержании» дерево и значки.
- В визуальном дереве Steampower дополнять содержание названием точки из данных приборов. Отсутствующие значения выводить пустыми, сохраняя нули.
- В визуальном дереве Steampower показывать значки знаков также для групп с заданным знаком.
- В визуальном дереве Steampower скрывать колонку источника, когда ссылочных строк нет.
- В новом интерфейсе Avalonia показывать полную tree_schema на вкладке «Шаблоны» с корнем из БД из результата расчёта без запроса при переключении вкладок. Раскрытие «Единого расчёта» задавать отдельно.
- Для единого расчёта брать единое поддерево `tree_schema`, связанное через `ParentId` от корня «Дебаланс». Не собирать его фильтрацией по `BalanceTemplate`, `SppTemplate` и `BalanceTotal`. Записи приборов оставлять отдельным входом. Обычный расчёт и структуру WPF не менять.
- В навигации Avalonia оставить верхние разделы «Мониторинг» и «Расчёт». Внутри «Расчёта» размещать панель периода и действий, затем вкладки «Единый расчёт», «Точки», «Ввод данных» и «Шаблон» последней. Шаблон загружать существующим workflow расчёта.
- В обоих клиентах автоматически читать со сверкой только замороженный архив. Для незамороженного архива ждать команду «Выбрать действие» и предложить чтение сохранённого расчёта либо пересчёт; если архива нет, команда запускает расчёт по текущей структуре. Отдельную кнопку открытия архива не показывать. В WPF сохранить старые вкладки и структуру расчёта.
- В верхней панели Avalonia слева размещать сначала «Расчёт», затем «Мониторинг», справа — кнопку БД рядом с состоянием подключений. Переключать один ContentControl через MainViewModel.ActiveWorkspace, по умолчанию открывать «Расчёт».
- При изменении навигации Avalonia не менять `App.*`, если пользователь отдельно не разрешил правки запуска или состава приложения.
- В Common/Meters держать месячный кэш показаний отдельно от кэша расчётов. Для Energy сохранять исходное время и учитывать разные правила включения полуночи в расчёте и дневной расшифровке.
- При удалении отдельных маршрутов Steampower сохранять методы расчёта из снимка и вспомогательные методы HTTP-шлюза. После правки проверять компиляцию до запуска тестов.
- При ошибках перезаписи сборочных DLL сначала устанавливать удерживающий процесс. Не предполагать, что запущен GUI-клиент.
- После изменений Avalonia проверять обычные выходные каталоги проекта и решения. Сборка в bin/verification не обновляет запускаемый клиент.
- Перед удалением Avalonia view сверять его реальные вызовы и DataTemplate; `Views/Dialogs` и `Views/Legacy` — разные каталоги.
- Для проверки RelayCommand учитывать сгенерированные имена, общую маршрутизацию через MainViewModel и разметку обоих клиентов; XAML из Legacy исключён из сборки Avalonia.
- В TemplatesView Avalonia сохранять вывод Type, Node и Parent для всех строк с IsDocumentRoot = false.
- В едином шаблоне единственный объект «Дебаланс» с ParentId = 0 является корнем; новые ветки добавлять под него, а перенос в пустую область дерева не должен создавать второй корень.
- Не обращаться из `EnergyGate.Clients.Common` к internal-помощникам Core; клиентские преобразования оставлять в `ClientMapper`, не расширяя публичность Core API только ради повторного использования.
- При пустом `UnifiedWorkspace` сохранять привязку сверки к обычным узлам WPF; проверять оба режима при изменении загрузки дерева.
- Для защиты архива в WPF и Avalonia выводить слева перед датой один значок через конвертер состояния, с цветом и подсказкой действия.
- В содержании расчёта Avalonia выводить группы и объекты чёрным, точки с `IsPoint` — синим. Сохранять эти цвета в предпросмотре, Excel, PDF и печати.
- Для потокового опроса не требовать общей транзакции пакета или повторной отправки. Power опрашивается по последней дате прибора, Energy — по расписанию. Правила архивов и ручного ввода рассматривать отдельно.
- Перед признанием метода неиспользуемым искать вызовы по всему репозиторию, включая интеграционные и Docker-тесты.
- В Steampower EF DataAccess преобразует `sign` таблиц `tree_schema` и `arch_tree_schema` в nullable `TreeSign`, сохраняя в БД коды `in`, `out`, `spr` и `NULL`. DTO текущей структуры и CRUD используют enum напрямую. JSON-поле `Sign` сериализуется как enum-токен (`plus`, `minus`, `reference`, `none`, `other`); прежние коды принимаются при чтении. Символы GUI задаются в `DescriptionAttribute` `TreeSign` и берутся через `ToDisplaySign`.
- При массовом переподчинении узлов `tree_schema` после вставки родителя не включать новую строку в `UPDATE` его детей, чтобы не создать ссылку узла на самого себя.
