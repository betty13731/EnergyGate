# Avalonia 11 to Avalonia 12 migration

Use only for an intentional Avalonia 11 -> 12 migration. For routine work in a project already on Avalonia 12, use the relevant regular skill instead.

- Confirm the actual starting and target package versions from project/central package files and lockfiles. Do not assume a migration starts at 11.3.12 or targets a prerelease.
- Read current official Avalonia 12 migration and breaking-change documentation before editing; the upstream plugin's generated catalog may track a specific release candidate and can be stale.
- Inventory affected packages, target frameworks, platform bootstrapping, XAML compiler settings, styles, renderers, and native integrations before making changes.
- Separate required compile/runtime fixes from optional refactoring. Upgrade a coherent package set and validate each supported platform.
- Use compiler/XAML diagnostics and focused tests to drive changes. Do not suppress new warnings or add compatibility workarounds without confirming the API contract.
- Verify startup, XAML parsing, binding/resource resolution, input, windowing/popups, rendering, deployment, and trimming/AOT if used.
- Record remaining platform limitations and exact package versions; do not claim a migration complete based only on a successful build.
