# .claude — shared Claude Code setup for ZEN36

Claude Code reads this folder automatically. It is committed so every PC works the same way.

| Path | What it is | Loaded when |
|---|---|---|
| `../CLAUDE.md` | Golden rules | Every session, always |
| `settings.json` | Shared permissions (allowed read-only commands, protected files) | Every session |
| `settings.local.json` | Your own machine's settings | Every session, **gitignored**, never commit |
| `rules/*.md` | Rules for one area (backend, frontend, database, references) | Only when Claude works on matching files (`paths:` in each file) |
| `agents/*.md` | Mini agents with their own context window and a cheaper model | When Claude delegates, or you ask: "use reference-scout to…" |
| `skills/<name>/SKILL.md` | Step-by-step playbooks | When you type `/<name>`, or Claude sees it fits |
| `notes/STATE.md` | Where we stopped, across PCs | Read at the start of a session |
| `notes/WORKFLOW.md` | How we work, token habits, Claude Code tips | When needed |

## Mini agents

| Agent | Model | Tools | Use it for |
|---|---|---|---|
| `reference-scout` | haiku | read only | "How does ERPNext / iDempiere / Fineract do X?" Returns a short answer with file:line, never dumps code |
| `test-runner` | haiku | read + shell | Run builds/tests, return only the failures |
| `arch-reviewer` | sonnet | read only | Check a change against the module and layer rules |
| `pg-reviewer` | sonnet | read only | Review PostgreSQL migrations, functions, indexes; explain T-SQL differences |
| `contract-checker` | sonnet | read only | Compare `contracts/openapi.yaml` with the DTOs, controllers and frontend types |

Why they save tokens: the agent reads the big files in **its own** context and hands back only a short
answer. The main session never holds the file dumps. A small model (haiku) does the cheap searching.

## Skills

| Skill | What it does |
|---|---|
| `/zen-handoff` | End of a session on one PC: update `notes/STATE.md` so the next PC can pick up |
| `/zen-new-module` | Scaffold a new backend module the standard way (layers, schema, contracts, tests, manifest) |
| `/zen-add-entity` | Add a table to a module: pick the base class, EF config, migration, SQL script, tests |
| `/zen-add-endpoint` | Contract-first endpoint: OpenAPI → DTO → validator → service → controller → frontend → tests |

All of them call `tools/zen.ps1` (check, build, test, test-all, migration, sql, run, front) instead of
rebuilding long commands each time.

## Adding more
- **Agent:** a new `agents/<name>.md` with `name`, `description` (say *when* to use it), `tools`, `model`.
  Keep the tool list as small as the job allows.
- **Skill:** a new `skills/<name>/SKILL.md` with `name` and `description`, then the steps.
- **Rule for an area:** a new `rules/<area>.md` with `paths:` globs so it loads only when relevant.
- Add a row to the tables above.
