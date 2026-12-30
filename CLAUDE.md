# Project: Apoptosis

A 1-4 player co-op FPS: immune cells defend an organ. Godot 4.8, C# on .NET 10, Windows only. It is a port of the Roblox game Immune Defense.

## Rules
- **The Roblox version is the ground truth:** `/home/kotaf/Documents/roblox`, frozen at commit `f7501d7`. Never change it. When in doubt, do what it does. Every difference goes on the list in `HANDOFF.md`.
- **Designer, builder, reviewer:** every step gets a one-page brief, then the work, then a fresh reviewer who compares Godot with Roblox side by side (usability, reference accuracy, quality; at least 8 of 10 in each, nothing serious). After three failed rounds, show the user both as pictures and go on with something else.
- **Stop for the user after every phase** (`.scratch/port/spec.md`), and once more as soon as movement works.
- **`bash tools/check.sh` must pass before every commit.** Commit and push after every passed step, with tests.
- **Unsure? Make it a setting** and give the user the options.
- **Never a squeaky or high-pitched sound.** Combat sounds are punchy, not muffled.
- **Keep `HANDOFF.md` current** (lessons, process, thematic decisions, differences) in the same commit as the work. New HUD or menus go on `docs/ui-art-list.md`.
- No perk, card or ultimate may pay for keeping an enemy alive, or take the challenge away.
- Before placing a model or building a place, read section 4b of `HANDOFF.md`.
- One Godot unit is one Roblox stud. `rules/` never uses Godot. Rules run on the host, also when playing alone.

## Questions about the code
Both folders have a graphify map in `graphify-out/` (rebuild with `graphify update .` after changing code). Use it before the first grep or file read: `graphify outline FILE`, `graphify callers NAME`, `graphify query "..."`. The Luau map misses some functions; search with grep for those. Put this rule in every subagent prompt that explores code.

## Agent skills

### Issue tracker

Specs and tickets are markdown files in `.scratch/`. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default labels. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.
