# Avalonia testing, diagnostics and performance

Use for UI tests, headless rendering, DevTools, runtime XAML/binding failures, profiling, and hardening.

- Reproduce the symptom before changing architecture. Pick the narrowest verification level that can observe the behavior: unit, headless, render, UI automation, or manual platform run.
- Headless tests are useful for deterministic layout, bindings, and rendering, but do not validate native input, desktop popups, GPU backends, or platform dialogs unless specifically configured.
- For missing or blank content inspect the live visual/logical tree, data context, bindings, resources, control bounds, visibility, clipping, and rendering output.
- Capture complete logs and first-chance exceptions. Distinguish parse/build errors, binding diagnostics, resource errors, and runtime exceptions.
- Use DevTools/diagnostics or profiling to establish the cause before optimization. Measure representative workloads and compare before/after.
- Add regression tests for the failure class when deterministic; use a manual checklist for platform-specific behavior that automation cannot cover.
- Keep verification claims precise: compilation is not runtime verification, and runtime startup is not proof every view path was exercised.
