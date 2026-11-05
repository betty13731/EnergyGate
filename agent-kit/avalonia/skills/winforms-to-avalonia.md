# WinForms to Avalonia migration

Use only when migrating a WinForms UI or component to Avalonia.

- Inventory behavior, data flow, validation, keyboard shortcuts, and event ordering before replacing controls.
- Map controls to Avalonia equivalents by behavior, not by name; WinForms layout/events and Avalonia retained-mode layout/routed events differ.
- Move logic from event-heavy code-behind into view models/services where suitable. Keep unavoidable platform input/rendering in a narrow view adapter.
- Replace synchronous blocking work with async flows and explicit UI-thread updates; prevent cross-thread control access.
- Rebuild layout with Avalonia panels and constraints; verify resize, DPI, fonts, focus, tab order, and scrolling.
- Replace drawing with Avalonia controls/geometry/custom rendering only where needed; dispose bitmaps and native resources.
- Verify each important workflow, including validation, cancellation, keyboard behavior, and error states, not only the initial screen.
