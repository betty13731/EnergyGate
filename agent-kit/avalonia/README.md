# Portable Avalonia agent kit

A copyable, agent-neutral set of instructions for developing, debugging, reviewing, and porting Avalonia applications. It is documentation only: it adds no packages or runtime dependencies to the application.

For a concise explanation of the kit and the workflow agents should follow, see [`skill.md`](skill.md). The detailed entry point and rules are in [`AGENTS.md`](AGENTS.md).

## Use in another application

1. Copy this `avalonia` directory into the new repository (for example, as `agent-kit/avalonia`).
2. Ask any coding agent: `Read agent-kit/avalonia/AGENTS.md and the matching skill in agent-kit/avalonia/skills before changing Avalonia code.`
3. For automatic discovery by AGENTS.md-aware tools, add that same instruction to the destination repository's root `AGENTS.md`. For GitHub Copilot, also add it to `.github/copilot-instructions.md`.
4. Check the target `.csproj` and use the kit's version guidance. The source plugin's default is Avalonia 11.3.12; this repository's Avalonia clients currently use 12.1.6. Never assume an example matches the target version without checking.

## Agent discovery in this repository

The repository exposes the same kit through the instruction files already used by common coding agents:

| Agent | Entry point |
|---|---|
| AGENTS.md-aware agents and Codex | `AGENTS.md` |
| GitHub Copilot | `.github/copilot-instructions.md` |

Each entry point only points to `agent-kit/avalonia/AGENTS.md`; the kit remains the single source of Avalonia guidance. Agents with another instruction-file convention should use the same one-line pointer in that convention instead of copying the rules.

The folder is self-contained; the skill files do not depend on upstream paths or hidden plugin metadata. Use `AGENTS.md` as the entry point, then read only the relevant skill(s). Migration skills apply only when migrating from the named source technology. `avalonia-12-migration` applies only to actual Avalonia 12 upgrade work.

## Included skills

- Core: bootstrap/lifetime, XAML/bindings, views/templates, styles/resources, controls/popups, input/commands, layout/virtualization, threading, rendering, platform services, accessibility, testing/diagnostics.
- Product design: design systems and Fluent design.
- Migration: HTML/CSS, WinForms, WPF, WinUI to Avalonia; Avalonia 11 to 12.

## Provenance and license

The workflow is an adapted, condensed derivative of the MIT-licensed [Development Plugin for Avalonia](https://github.com/wieslawsoltes/development-plugin-for-avalonia), reviewed at commit `95cccf7118f42d9e7fbd479ccedeb3b012f4d421`. The upstream copyright and license are preserved in `LICENSE.upstream`. The project-specific, version and portability guidance is maintained for this repository. Upstream documentation and Avalonia APIs can change; verify against current official Avalonia guidance and the target package version.
