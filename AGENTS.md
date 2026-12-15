# EnergyGate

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
- Инициализацию опроса запускать один раз при старте; после неудачи ждать явного нажатия «Принудительно загрузить порты», без автоматических повторов.
- Запрещать смену режима опроса во время инициализации портов и отражать это в состоянии UI.
- Для Avalonia smoke-запусков не считать подмену `LOCALAPPDATA` изоляцией `Environment.SpecialFolder.LocalApplicationData`; проверять фактический путь кэша до запуска или не запускать приложение, если старт очищает пользовательские данные.
- Для Avalonia Build MCP проверять каталог инструментов; в этом репозитории конфигурация MCP находится в корневом `.mcp.json`, а семейство `mcp_avalonia_docs_*` может быть уже подключено, даже если `web_fetch` страницы документации заблокирован.
- На текущем этапе все клиенты WebAPI работают с правами администратора EnergyGate без входа через LDAP. Требования к входу для будущего клиента определять отдельно.
- В `POST /api/device-polling/batches` передавать команды строковыми именами единого `DbCommandType`, сохраняя список разрешённых команд, проверку пакета и формат подтверждения.
- Для записей Steampower проверять данные на сервере до записи и подтверждать сохранение клиенту после фиксации в БД.
- Для WebAPI переиспользовать контракты и профили AutoMapper бизнес-слоя. Отдельные DTO оставлять для отличающихся HTTP-форматов в существующих проектах.
- Длительную операцию Steampower реализовывать изменением существующего workflow и его контрактов, без отдельного слоя сервисов операций.
