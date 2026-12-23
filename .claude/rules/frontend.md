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
  `@theme`, no tailwind.config), Biome (not ESLint/Prettier), npm (`package-lock.json`), native `fetch`, `openapi-typescript` for
  types (`npm run gen:api`, file `src/lib/api/schema.d.ts` is generated and gitignored).
- **UI kit (chosen 2026-12-23): our own set in `src/components/ui`**, built on Radix (behaviour), Tailwind, lucide icons, TanStack
  Table and sonner. Pages import from `@/components/ui` and never style raw controls. Missing something? Add it there, show it on
  `/design`. Don't add a second library for the same job.
- **Colours only through tokens** (`bg-surface`, `text-ink`, `text-muted`, `bg-primary`, `border-line`...), never `slate-*`, `white` or
  hex: that is what makes skins and dark mode work. Skins: `src/lib/theme/skins.ts`. Check new screens in dark mode and at 375 px.
- **Screens are tabs** (`frontend/README.md`): client components in `src/screens`, listed in `src/lib/screens.ts` (which also makes
  the menu). Never add a page under `src/app` for one. Read with `useQuery` + `clientApi` (through the BFF `app/api/[...path]`),
  link with `ScreenLink`, and after a successful save call `useScreenTab().setUnsaved(false)`.
- Before saying a frontend change is done: `tools/zen.ps1 front`, then look at it in a browser.
- **Study `references/erp-react/` for patterns only** (idurar is AGPL: never copy its code).
- **Session:** call the backend only through `clientApi` (browser) or `lib/api/server.ts` (server). Never hand a token to a client component. Every new screen states its permissions in `needs`.
- **Reuse:** check "Shared pieces" in `frontend/README.md` first. Anything a second screen could use is built as a component, not inside the screen.
