# Avalonia controls, windows and popups

Use for control contracts, control themes, windows, popups, flyouts, menus, tray, and notifications.

- Separate a control's public contract, its template, and the host surface that owns it. Prefer built-in controls before authoring a custom control.
- Use a `TemplatedControl` when consumers should restyle a control via a control theme; use a `UserControl` for fixed composition; use a custom control only when its behavior/API warrants it.
- For popups and overlays, set and verify placement target, placement mode, data context, visual root, close behavior, keyboard focus, and lifetime.
- Do not assume popup content shares the same visual/logical tree or inherits data context exactly like inline content. Bind explicitly and test platform behavior.
- Keep window creation and native window services at the application/platform boundary. Handle owner, activation, shutdown, and cancellation deliberately.
- Verify keyboard navigation, focus restoration, dismissal, and accessibility for menus and transient surfaces.
- On platform-specific issues, reproduce on the target platform; native decorations and popup behavior can differ.
