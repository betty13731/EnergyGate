# WinUI to Avalonia migration

Use only when migrating a WinUI/Windows App SDK interface to Avalonia.

- Identify which APIs are WinUI-specific and which business behavior can remain shared before changing views.
- Map controls, dependency properties, visual states, resource dictionaries, navigation, and window services to Avalonia-native concepts; similar names do not guarantee equivalent behavior.
- Replace dispatcher and platform services with Avalonia APIs or explicit platform abstractions.
- Revisit XAML compilation, compiled bindings, templates, namescopes, resource scopes, and theme variants for Avalonia semantics.
- Keep Windows App SDK dependencies out of cross-platform view models and common UI libraries unless Windows-only behavior is explicit.
- Recheck pointer/keyboard input, focus, windowing, dialogs, DPI, and accessibility on every supported platform.
- Test real workflows and platform differences; do not treat successful conversion or compilation as parity.
