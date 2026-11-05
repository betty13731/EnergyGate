# Avalonia layout and virtualization

Use for panels, measure/arrange, custom layouts, scrolling, item virtualization, and large collections.

- Define the layout contract first: desired size, final bounds, constraints, and when measure/arrange must be invalidated.
- Prefer built-in panels and virtualizing/recycling item controls. Confirm that the chosen items panel actually virtualizes in the host layout.
- Keep item templates and per-item converters lightweight. Avoid expensive tree walks, I/O, or repeated allocations in measure/arrange paths.
- Use `InvalidateMeasure` or `InvalidateArrange` only when the corresponding inputs changed; do not mask stale state with continuous invalidation.
- Check parent constraints, `MinWidth`/`MaxWidth`, star sizing, `Viewbox`, clipping, and actual final bounds when content is missing or unexpectedly small.
- Consider scrolling and virtualization together: a non-constraining parent can prevent the scroll viewer from receiving a useful viewport.
- Measure before optimizing. Test representative data sizes and resizing behavior, not only a single static window size.
