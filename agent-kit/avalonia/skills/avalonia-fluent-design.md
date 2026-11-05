# Avalonia Fluent design

Use when the application explicitly uses Avalonia Fluent theme or requests Microsoft Fluent visual language.

- Confirm the installed Fluent theme package/version and its setup before using theme-specific APIs or resource keys.
- Prefer theme resources and supported control variants over duplicating default templates. Add custom palettes through documented theme resources.
- Keep semantic colors and theme variants consistent across light/dark modes; test contrast and status colors in each supported variant.
- Use Fluent visual language selectively: hierarchy, restrained surfaces, typography, and predictable interaction matter more than decorative effects.
- Do not assume WinUI/Windows App SDK controls, properties, or animations exist in Avalonia merely because the design language is similar.
- Verify controls in the actual target theme and platform. Check focus, hover, disabled, validation, and high-DPI states.
