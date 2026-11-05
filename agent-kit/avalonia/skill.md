---
name: avalonia-agent-kit
description: Agent-neutral workflow and reusable guidance for building, debugging, reviewing, and porting Avalonia applications. Read for Avalonia work; route to the smallest matching skill in skills/.
---

# What this kit is

This directory is a portable set of instructions for coding agents working on Avalonia applications. It collects practical guidance on XAML/MVVM, bindings, views and templates, styles/resources, controls and popups, input, layout, threading, rendering, platform services, accessibility, testing/diagnostics, visual design, and migration from other UI frameworks.

It is guidance only: copying it into an application does not add packages, code, runtime behavior, or a dependency on the upstream plugin. The content is organized as concise topic skills so an agent can read only what applies to a task instead of loading a large reference corpus every time.

# How to use it

1. Read `AGENTS.md` for the shared Avalonia workflow and verification rules.
2. Inspect the target project's `.csproj` and determine the exact Avalonia version and target platform.
3. Read the one or two relevant files in `skills/`; for a multi-topic UI issue, use `skills/avalonia-operations-checklist.md`.
4. Verify framework-specific APIs against the official Avalonia guidance and the installed package version.
5. For UI defects, inspect runtime bindings, resources, namescopes, lifecycle, layout bounds, rendering, and input. A successful build alone does not establish that the UI works.

When copying this directory to another repository, follow `AGENT-ADAPTERS.md` to connect its `AGENTS.md` entry point to the instruction mechanism of the selected agent. The same kit can be used by AGENTS.md-aware tools, Copilot, Claude Code, Gemini CLI, Cursor, or another agent by adding a short pointer in that project's instructions or explicitly asking the agent to read this file.

# Version note

The source Development Plugin for Avalonia defaults to Avalonia 11.3.12 and maintains a separate Avalonia 12 migration lane. The EnergyGate Steampower Avalonia client currently uses Avalonia 12.1.4. These versions are context, not requirements: always use the target application's actual package versions. Do not copy upstream API examples without validating them against the target version and current official documentation.

# Provenance

This kit is a condensed, adapted workflow based on the MIT-licensed [Development Plugin for Avalonia](https://github.com/wieslawsoltes/development-plugin-for-avalonia), reviewed at commit `95cccf7118f42d9e7fbd479ccedeb3b012f4d421`. It preserves the upstream license in `LICENSE.upstream`; attribution and scope are documented in `SOURCES.md`.
