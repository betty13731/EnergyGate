# Sources and scope

This bundle adapts the practical workflow themes from the MIT-licensed [Development Plugin for Avalonia](https://github.com/wieslawsoltes/development-plugin-for-avalonia), reviewed at commit `95cccf7118f42d9e7fbd479ccedeb3b012f4d421`:

- focused skill routing instead of loading an entire reference corpus for each task;
- Avalonia-native XAML, MVVM, bindings, resources, controls, input, layout, threading, rendering, platform services, accessibility, and diagnostics;
- migration workflows for WPF, WinForms, WinUI, HTML/CSS, and Avalonia 11 -> 12;
- version checks and runtime verification instead of relying on compilation alone.

The upstream project declares MIT licensing; its notice and terms are in `LICENSE.upstream`. This bundle is an adapted workflow, not a byte-for-byte copy of the upstream repository. It intentionally excludes plugin manifests, generated API indexes, scripts, artwork, and long reference documents so the copied directory remains small and agent-neutral.

For current framework behavior and exact signatures, use official Avalonia documentation/Build MCP and inspect the target project's installed package version. This bundle is guidance, not an API specification.
