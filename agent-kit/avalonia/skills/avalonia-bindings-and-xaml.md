# Avalonia bindings and XAML

Use for binding failures, compiled bindings, converters, runtime XAML, markup extensions, and XAML build/runtime errors.

- Prefer compiled bindings and set an accurate `x:DataType` at each typed view/template boundary. Turn compilation errors into corrections, not runtime fallbacks.
- Verify the actual binding source and data context at every template boundary. Use explicit ancestor/element references only when their scope is valid.
- Distinguish binding syntax from WPF syntax; use Avalonia properties, selectors, markup extensions, and routed events.
- Keep converters small, deterministic, and null-safe. Return the framework's no-op/unset value where appropriate; do not turn invalid input into misleading display data.
- Resource references depend on scope and namescope. Verify the defining resource dictionary, key, merge order, and whether a resource is static or theme/dynamic.
- Treat runtime XAML loading as an explicit tradeoff involving errors, trimming, and AOT; prefer build-time XAML for known views.
- Diagnose in order: XAML parse/build output -> data context/type -> property path -> notification -> converter -> resource resolution -> final control state.
