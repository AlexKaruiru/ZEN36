# How we work with Claude on ZEN36

## Session habits
- **Start:** Claude reads `CLAUDE.md` on its own. Ask it to read `.claude/notes/STATE.md` too, or just say "pick up".
- **One task per session.** Use `/clear` between unrelated tasks (CLAUDE.md and rules stay loaded).
- **Long task:** `/compact keep the decisions and the files changed` before the context fills, not after.
- **Stop / switch PC:** `/zen-handoff`, then commit and push.
- **Plan big changes first:** Shift+Tab to plan mode (or `/plan`). Claude reads but can't edit until you accept.
- **Undo:** Esc Esc (or `/rewind`) goes back to an earlier point in the conversation and code.

## Saving tokens
| Habit | Why |
|---|---|
| Ask `reference-scout` about `references/`, don't let the main session grep it | 56k files; the scout reads them in its own context on haiku and returns ~20 lines |
| Let `test-runner` run builds and tests | Build logs are long; you get only the failures |
| Use `tools/zen.ps1` (check, build, test, migration…) | One short line; output already filtered to errors and totals |
| Use `/zen-add-entity`, `/zen-add-endpoint`, `/zen-new-module` | The steps and file paths are written down, so Claude doesn't re-explore the code |
| Copy the Ledger as the pattern | It's the reference module; no need to read other modules or references |
| Point at files with `@path` (e.g. `@plan.md`) | Claude doesn't have to search for them |
| Name the section: "plan.md §7" not "the plan" | It reads one part, not the whole file |
| Keep `CLAUDE.md` short; area detail goes in `.claude/rules/` with `paths:` | Rules load only when those files are touched |
| `/btw <question>` for a quick side question | The answer isn't added to the conversation |
| `/context` and `/cost` (or `/usage`) | See what fills the context and what it costs |
| `/model`: a cheaper model for simple edits, the strongest for design and ledger logic | Pay for depth only where it matters |
| `/simplify` after a feature, `/code-review` before committing | Small focused passes instead of long back-and-forth |

## Takeaways from the Claude Code cheatsheet
(support.claude.com article "Claude Code cheatsheet", read 2026-12-15)
- Custom commands are now **skills**: `.claude/skills/<name>/SKILL.md` (old `.claude/commands/` still works).
- `/agents` lists, creates and edits subagents; `/skills` lists skills; `/hooks` manages hooks; `/memory` edits CLAUDE.md files.
- `/init` writes a starter CLAUDE.md (we wrote ours by hand from plan.md).
- Shift+Tab cycles permission modes: auto → manual → accept edits → plan.
- `@` + path references a file; `?` shows the shortcuts for your terminal; Ctrl+R searches prompt history.
- Subagents are meant for running tests, searching big codebases and reviewing code, each with its own context.
- Hooks run a shell command at fixed points (before a tool, after an edit, session start): good later for
  auto-formatting (`dotnet format`, the frontend formatter) once code exists.

## Takeaways from KairoOnNext's CLAUDE.md
- Commit the rules so every PC and teammate shares them; keep secrets (DB passwords) out.
- The CLAUDE.md is a short distillation; deeper docs (here `plan.md`) stay the source of truth.
- Number the golden rules and write the *why* when a rule came from a real incident.
- Task playbooks as skills (`/kairo-backend`, `/kairo-git`…). Ours: `/zen-…`. Add one when a task repeats.
- "Verify a file or flag a doc names still exists before acting on it."
- When an incident teaches something, add it to the right rule file with the date.

## Later (when code exists)
- Hook: run the formatter after each edit (PostToolUse on Edit/Write).
- Skill: `/zen-contract` (change OpenAPI → regenerate clients → update both backends' tests).
- Skill: `/zen-posting-rule` (add a posting rule with balanced-journal tests).
- Agent: `contract-checker` (runs the shared contract test suite against .NET, later Java).
