# Avalonia bootstrap and application lifetime

Use for `AppBuilder`, startup, dependency injection, desktop/mobile lifetime, shutdown, and startup failures.

- Trace startup in order: entry point -> `AppBuilder` -> platform configuration -> application initialization -> service construction -> lifetime/window creation.
- Keep platform setup in the platform-specific host. Share only code that is independent of windowing/platform APIs.
- Register services before resolving view models/windows; avoid resolving application services during static initialization.
- Choose shutdown and main-window behavior explicitly for the target lifetime. Dispose owned providers, subscriptions, timers, and native resources at shutdown.
- Surface startup exceptions with actionable logs and a failure UI; do not silently substitute an empty window or default service.
- Verify the actual target framework, platform bootstrap and deployment mode. A successful compile does not prove native runtime dependencies are present.
- For startup bugs, capture the first thrown exception and its complete inner-exception chain; later failures may be cascading symptoms.
