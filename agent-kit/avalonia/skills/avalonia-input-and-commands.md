# Avalonia input and commands

Use for routed events, pointer/keyboard input, focus, gestures, drag/drop, and command binding.

- Prefer commands for semantic actions and bindings for state; use routed input handlers for genuinely view-specific gestures or coordinates.
- Know the routed event strategy and mark events handled only when the current interaction should prevent ancestor/default handling.
- Verify event source, pointer position coordinate space, capture, and hit-test behavior. Transform coordinates when the input surface is scaled or transformed.
- Do not let a click on a child marker/button be interpreted as a click on the background canvas. Resolve ownership using explicit hit testing or handled events.
- Keep keyboard access and focus visible; do not make a pointer-only interaction the sole route to an operation.
- For drag/drop, specify data formats, supported effects, cancellation, and cleanup. Avoid assumptions from WPF routed input APIs.
- Test input in a live window on target platforms; headless tests do not validate native pointer/keyboard integration.
