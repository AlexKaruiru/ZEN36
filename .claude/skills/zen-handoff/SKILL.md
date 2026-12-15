---
name: zen-handoff
description: End-of-session handoff for ZEN36 when switching PCs. Updates .claude/notes/STATE.md with what was done, what is untested, what is uncommitted and the next step, so a session on another PC can pick up. Use when the user says they are stopping, switching PC, or asks to update the state.
---

# /zen-handoff

1. Run `git status --short` and `git log --oneline -5` in the repo root.
2. Open `.claude/notes/STATE.md` and rewrite the **Now** section (don't append forever):
   - **Date** (absolute, e.g. 2026-12-15) and which PC if the user said.
   - **Done this session:** short bullets.
   - **Uncommitted:** files/folders from `git status`, grouped. Say plainly if the user still needs to commit and push.
   - **Untested / unverified:** anything built but not run.
   - **Next step:** one or two concrete actions.
   - **Open questions** for the user.
3. Move the previous **Now** into **History** as 2–4 lines (keep History to the last ~10 entries).
4. If a decision was made this session, check it is also in `plan.md` §0 (Decisions made); if not, ask the
   user whether to add it. Don't edit `plan.md` without asking.
5. Tell the user in 3–5 lines what you wrote and remind them to commit and push so the other PC gets it.
   Don't commit or push yourself.
