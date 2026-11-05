# Avalonia threading and dispatcher

Use for asynchronous UI flows, dispatcher operations, timers, background work, and thread-affinity bugs.

- Identify which state may be accessed off-thread and which control/observable state must be changed on the UI thread.
- Make dispatcher boundaries explicit with Avalonia UI-thread APIs; do not rely on accidental synchronization-context capture across library boundaries.
- Move expensive I/O or CPU/rendering work off-thread only when inputs are safe to read there; marshal resulting UI changes back to the UI thread.
- Use cancellation and disposal for long-running work, timers, subscriptions, and view-scoped operations. Avoid fire-and-forget tasks without an error-reporting path.
- Prevent stale async results from overwriting newer selections by using cancellation, request IDs, or equivalent ownership checks.
- Choose dispatcher priority deliberately when ordering or responsiveness matters; avoid posting loops that starve input/rendering.
- Diagnose thread errors at the first state mutation and preserve the original exception; do not silence failures with broad catches.
