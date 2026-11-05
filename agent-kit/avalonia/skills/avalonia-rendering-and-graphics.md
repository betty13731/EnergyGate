# Avalonia rendering and graphics

Use for animation, custom drawing, geometry, hit testing, compositor features, Skia, or graphics interop.

- Prefer built-in controls, transitions, and drawing primitives before custom rendering or a frame loop.
- Keep the scene/model separate from rendering mechanics. Define ownership and lifetime for bitmaps, streams, native handles, and GPU resources.
- Keep `Render` overrides small and deterministic; invalidate only when rendered state changes.
- For PDF/image rendering, validate the embedded/loaded resource, page count, pixel dimensions, stream lifetime, bitmap decode, UI-thread assignment, and final layout bounds separately.
- Align rendering resolution and UI units deliberately. Convert device pixels, points, and Avalonia logical units explicitly; account for scaling and transformations in pointer hit testing.
- Keep platform interop at a narrow boundary and isolate it from view models. Dispose all native/PDF resources predictably.
- Use compositor/Skia/OpenGL/Vulkan interop only for a demonstrated need and verify on each supported rendering backend/platform.
