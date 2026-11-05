# Connecting this kit to coding agents

The kit is agent-neutral. `AGENTS.md` is the canonical entry point; supported tools may also read their own project instruction file.

## Copy and activate

1. Copy the complete `avalonia` directory into the target repository, e.g. `agent-kit/avalonia/`.
2. Add this one-line pointer to the repository's root `AGENTS.md` (create it if appropriate):

   `For Avalonia work, read agent-kit/avalonia/AGENTS.md and the matching skill in agent-kit/avalonia/skills/.`

3. If the agent does not discover `AGENTS.md`, use the same instruction file as its project guidance or ask the agent to read the path explicitly.

This repository already provides pointers for AGENTS.md-aware tools and GitHub Copilot. They point to the same `agent-kit/avalonia/AGENTS.md` entry point so guidance does not diverge between agents. For another agent, add only the same one-line pointer to its existing project instruction file.

## Common agent instruction files

- GitHub Copilot: add the pointer to `.github/copilot-instructions.md` or an applicable `.instructions.md` file.
- Claude Code: add the pointer to `CLAUDE.md`.
- Gemini CLI: add the pointer to `GEMINI.md`.
- Cursor: add the pointer in the project's `.cursor/rules/` project rule.
- Other agents: use their repository-level instruction mechanism, or explicitly point them to `agent-kit/avalonia/AGENTS.md` in the task prompt.

Keep the pointer short; the kit remains the single source of Avalonia guidance. Merge with existing project rules instead of overwriting them.
