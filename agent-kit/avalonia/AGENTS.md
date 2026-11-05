# Avalonia agent instructions

Use this file as the entry point for Avalonia work. Keep these instructions framework-specific; follow the host repository's own instructions for its architecture, build, tests, and conventions.

## Before changes

1. Read the host project's agent instructions and inspect the target `.csproj`, `global.json`, and relevant source files.
2. Identify the exact Avalonia package versions and target frameworks. Do not assume the version used by this kit's source repository or upstream examples.
3. Reproduce the reported behavior and identify the relevant skill in `skills/`. For a task spanning areas, read only the few matching skills.
4. For Avalonia version-specific APIs, consult the official Avalonia documentation/Build MCP and confirm the API against the installed package version.

## Core rules

- Prefer Avalonia-native XAML, MVVM, commands, and typed `DataTemplate`s. Use compiled bindings with accurate `x:DataType` where supported and appropriate.
- Keep business rules in view models/services. Limit code-behind to view lifecycle, UI input, or platform rendering interop that cannot be expressed cleanly in XAML/MVVM.
- Avalonia is not WPF: do not port WPF triggers, dependency properties, dispatcher APIs, namescope assumptions, or control behavior by analogy.
- Make resource ownership, data context, template boundaries, namescopes, and popup placement explicit. Verify them in the running visual tree when behavior depends on them.
- Keep UI mutations on the Avalonia UI thread. Move expensive I/O/rendering off-thread only when safe, then explicitly return to the UI thread before changing UI state.
- Prefer built-in controls, panels, and virtualization. Add custom layout or drawing only for a demonstrated need.
- Keep changes surgical and consistent with the host repository. Do not add a package, abstraction, or framework-wide modernization unless required by the task.

## Verification

- Build the smallest affected project and run focused tests. Read full output; a successful build does not verify runtime XAML, resource lookup, bindings, layout, or rendering.
- For a UI defect, verify the running app when possible. Inspect the complete path: view/template creation -> binding/data context -> resource lookup -> lifecycle/behavior -> control bounds/layout -> rendering/input.
- For failures, report the observed error and the concrete fix. Do not claim a visual behavior is verified based on compilation alone.

## Skills

Read the matching self-contained file under `skills/`:

- App startup and shutdown: `skills/avalonia-bootstrap-and-lifetime.md`
- Bindings, XAML, converters and resource resolution: `skills/avalonia-bindings-and-xaml.md`
- Views, data templates, namescopes and tree inspection: `skills/avalonia-views-and-templating.md`
- Styling, attached properties, themes and assets: `skills/avalonia-styling-and-resources.md`
- Controls, windows, popups and overlays: `skills/avalonia-controls-and-windowing.md`
- Pointer/keyboard input and commands: `skills/avalonia-input-and-commands.md`
- Layout and virtualization: `skills/avalonia-layout-and-virtualization.md`
- UI threading and async flows: `skills/avalonia-threading-and-dispatcher.md`
- Drawing, geometry, animations and interop: `skills/avalonia-rendering-and-graphics.md`
- Platform integrations: `skills/avalonia-platform-services.md`
- Accessibility and validation: `skills/avalonia-accessibility-and-validation.md`
- Tests, diagnostics and performance: `skills/avalonia-testing-diagnostics-and-performance.md`
- Cross-cutting UI/debug verification: `skills/avalonia-operations-checklist.md`
- Visual design systems: `skills/avalonia-design-systems.md`
- Fluent theme/design: `skills/avalonia-fluent-design.md`
- Source conversion: `skills/html-css-to-avalonia.md`, `skills/winforms-to-avalonia.md`, `skills/wpf-to-avalonia.md`, or `skills/winui-to-avalonia.md`
- Avalonia 11 -> 12 upgrade: `skills/avalonia-12-migration.md`
