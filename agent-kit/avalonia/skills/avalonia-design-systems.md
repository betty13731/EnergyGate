# Avalonia design systems

Use for coherent visual systems, design tokens, dense workflow applications, and shared UI patterns.

- Inspect existing product patterns before designing. Preserve recognizable interaction and visual conventions unless the task calls for a deliberate redesign.
- Define a small set of semantic tokens for color, spacing, typography, borders, and state. Reuse tokens instead of scattering near-duplicate literals.
- Design hierarchy around the user's primary task; dense data-entry and operational screens need clear grouping, alignment, and compact but readable controls.
- Use consistent interaction states (default, hover, pressed, selected, disabled, error, busy) and ensure state is not conveyed by color alone.
- Keep reusable components limited to repeated patterns with a stable contract; avoid building a design system for a one-off screen.
- Respect resizing, localization, keyboard access, and text scaling when evaluating layout.
- Verify visual changes in the running app at representative sizes; document significant intentional changes against the prior UI.
