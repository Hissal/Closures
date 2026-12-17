# Agent instructions

## Project skills

Project skills are not committed: `skills-lock.json` pins them. In a checkout without `.agents/skills/`, restore them with `DISABLE_TELEMETRY=1 npx skills install --agent claude-code codex --frozen-lockfile` (Node 22 or later).

## Agent skills

### Issue tracker

GitHub Issues on `Hissal/Closures`, through the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

### Check commands

Edit loop: solution build and one test class. Task end: the full suite on net10.0 and both netstandard targets. CI runs net9.0 and pack. See `docs/agents/check-commands.md`.

### Style guide

When writing or reviewing code, read the coding guidance in `docs/agents/style-guide.md` and the tooling configuration in `.editorconfig` and `Directory.Build.props`. Tooling configuration wins; flag any disagreement.

### Packs

These are the project's pack guides. When a skill says to ask them for a need, load each one whose domain fits as a skill and state the need.

- `csharp-guide`: SDK-style .NET code. See `docs/agents/csharp.md`.
