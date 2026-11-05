# WPF to Avalonia migration

Use only when porting a WPF view or behavior to Avalonia.

- Treat the task as a behavioral migration, not XAML syntax conversion. Inspect bindings, commands, resources, templates, triggers, attached behaviors, and code-behind responsibilities.
- Map dependency properties to Avalonia properties, WPF triggers to Avalonia styles/selectors/classes/state, and resource dictionaries to Avalonia resource scopes deliberately.
- Replace WPF dispatcher usage with Avalonia UI-thread APIs. Check event routing, focus, hit testing, transforms, and coordinates against Avalonia semantics.
- Validate `DataContext`, compiled binding types, template boundaries, namescopes, resource lookup, and popup placement; these commonly differ in practice.
- Use Avalonia-native controls and platform services. Do not copy WPF-only controls, behavior packages, or assumptions into the Avalonia client.
- Keep shared business logic platform-independent, but keep framework-specific views and UI services in their respective client projects.
- Verify behavior in the live Avalonia app. A successful XAML build does not prove the WPF interaction was preserved.
