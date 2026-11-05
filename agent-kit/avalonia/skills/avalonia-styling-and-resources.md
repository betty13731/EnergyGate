# Avalonia styling, property system and resources

Use for styles, selectors, themes, attached properties, resource dictionaries, asset packaging, and theme variants.

- Put default visual behavior in styles/templates and state in view models; use attached properties only for a real cross-control behavior contract.
- Use Avalonia selectors and properties. WPF `Style.Triggers`, dependency-property metadata, and resource assumptions do not translate directly.
- Keep styles scoped and selectors specific enough to avoid unintended app-wide effects. Put reusable style resources at a deliberate shared scope.
- Make resource keys, dictionary merge order, theme variants, and overrides explicit. Check whether a static resource is resolved at load time or a dynamic resource is required.
- Package images, fonts, and other assets through the correct Avalonia resource item and use supported `avares://` URIs for runtime loads.
- Prefer built-in theme primitives; avoid duplicated hard-coded values when a shared token or brush already exists.
- Diagnose style issues by inspecting the live control type, classes, selector match, effective value, and resource scope.
