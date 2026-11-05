# HTML/CSS to Avalonia migration

Use only when translating a web UI or browser-based layout to Avalonia.

- Map semantic regions to Avalonia controls and panels; do not mechanically translate each DOM node into a control.
- Translate CSS layout intent to Avalonia Grid/StackPanel/WrapPanel/DockPanel and explicit constraints. CSS flex/grid, intrinsic sizing, and Avalonia measure/arrange have different behavior.
- Replace selectors/cascade with scoped Avalonia styles and classes; avoid recreating an unrestricted global cascade.
- Map browser state/events to observable view-model state, commands, and Avalonia routed input. Keep business behavior out of view code.
- Replace browser assets, URLs, and storage with Avalonia resources and platform services; verify packaging and URI semantics.
- Recheck responsive behavior at target window sizes, text scaling, focus, keyboard navigation, and accessibility.
- Compare behavior and screenshots at meaningful states; visual similarity alone does not establish feature parity.
