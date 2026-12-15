---
paths:
  - "frontend/**"
---

# Frontend rules (detail: plan.md §4)

- **The browser calls only our BFF** (Next.js route handlers). The BFF calls the backend. The frontend must
  work unchanged whether the backend is .NET or Java.
- **API types are generated from `contracts/` OpenAPI.** Never hand-write a type the contract already defines.
  If the frontend needs a new field, change the contract first.
- **Module visibility comes from the licence/entitlement endpoint.** Hiding a menu is cosmetic; the backend
  enforces. A module that is off shows an "access denied" screen, never broken calls.
- **Errors are ProblemDetails.** Show them through one shared message component, not ad-hoc text.
- **No hardcoded user-facing strings.** Use the i18n message files from day one.
- **Money is formatted, never computed, in the browser.** Totals and postings come from the backend.
- **Toolchain (chosen 2026-12-15):** Next.js 16 App Router, React 19, TypeScript strict, Tailwind v4 (CSS
  `@theme`, no tailwind.config), Biome (not ESLint/Prettier), pnpm, native `fetch`, `openapi-typescript` for
  types (`pnpm gen:api`, file `src/lib/api/schema.d.ts` is generated and gitignored).
- **UI kit** still open (plan.md §14). Record it here once chosen; don't add a second library for the same job.
- Server components read through `lib/api/server.ts`; the browser writes only through `lib/api/client.ts` →
  BFF `app/api/[...path]`. Module pages are wrapped in `<ModuleGuard code="...">`.
- npm is blocked on the office PC: frontend changes made there are untested until a full PC runs
  `tools/zen.ps1 front`; log that in `docs/TEST_LOG.md`.
- **Study `references/erp-react/` for patterns only** (idurar is AGPL: never copy its code).
