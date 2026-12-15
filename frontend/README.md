# frontend — Next.js 16 + BFF

Next.js 16 (App Router) · React 19 · TypeScript strict · Tailwind CSS v4 (CSS config, no tailwind.config) ·
Biome · pnpm. API types are generated from `../contracts/openapi.yaml`.

**Not installed yet:** the first PC can't reach the npm registry. On a PC that can:

```
corepack enable
pnpm install          # creates pnpm-lock.yaml: commit it
cp .env.example .env.local
pnpm dev              # runs gen:api first, then http://localhost:3000
pnpm typecheck && pnpm lint && pnpm build
```

| Path | What |
|---|---|
| `src/app/api/[...path]/route.ts` | BFF: browser → `/api/v1/*` → backend. Only `v1` is forwarded. |
| `src/lib/api/server.ts` | Server-component calls to the backend (never sent to the browser). |
| `src/lib/api/client.ts` | Browser calls, only through the BFF. |
| `src/lib/api/types.ts` | Names for the generated contract types (`schema.d.ts` is generated). |
| `src/lib/i18n/` | All user-facing text (`msg()`). |
| `src/lib/modules.ts` | Menu items per licensed module. |
| `src/components/module-guard.tsx` | "Not available" screen for unlicensed modules. |

UI kit (plan.md §14) not chosen yet. When it is (e.g. shadcn/ui: `pnpm dlx shadcn@latest init`), record it in
`.claude/rules/frontend.md`.
