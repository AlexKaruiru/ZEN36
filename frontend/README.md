# frontend — Next.js 16 + BFF

Next.js 16 (App Router) · React 19 · TypeScript strict · Tailwind CSS v4 (CSS config, no tailwind.config) ·
Biome · npm. API types are generated from `../contracts/openapi.yaml`.

```
npm ci                      # exact versions from package-lock.json
cp .env.example .env.local
npm run dev                 # makes the API types first, then http://localhost:3000 (backend on 5080)
npm run typecheck && npm run lint && npm test && npm run build
```

## Look and feel: where to change what

| To change | Edit |
|---|---|
| A colour skin, or add one | `src/lib/theme/skins.ts`: two numbers per skin, plus its name in `en.json` (`skin.<id>`). 15 ready-made; users can also pick any colour |
| The colour a customer starts with | `ZEN36_DEFAULT_SKIN` (a skin's name, or a brand colour like `"#7b4b2a"`) and `ZEN36_DEFAULT_MODE` in `.env.local` |
| How round corners are | `--round` in `src/app/globals.css` |
| Font | `--font-sans` in `src/app/globals.css` (loaded in `src/app/layout.tsx`) |
| Greys, dark mode, success/warning/danger colours | the tokens in `src/app/globals.css`, each as `light-dark(light, dark)` |
| How every button, field, table or dialog looks | that one file in `src/components/ui/` |

Users pick their own colour and light/dark in the header or at `/settings/appearance`; it is kept in a cookie, so pages arrive
in the right colours. `/design` (development only) shows every component. `skins.test.ts` fails if a skin makes text hard to read.

**Rules:** pages use `@/components/ui` and never style raw buttons, inputs or tables. Components use only token classes
(`bg-surface`, `text-muted`, `bg-primary`), never `bg-white` or `text-slate-500`. Below `md`, `DataTable` shows rows as cards.

## Signing in

- The browser holds one httpOnly cookie with both tokens; page code never sees a token. `src/lib/session/cookie.ts`
  packs it, because an administrator's token alone is longer than a cookie may be.
- `src/proxy.ts` runs before every page and API call: no session goes to `/login`, and a session about to end is renewed.
- The API route adds the token and refuses a page that was opened by another user of the same browser.
- When a session ends, the user signs in again in a box over the page. Typed work stays, and the refused call is repeated.
- One-click demo users show in development, or with `ZEN36_DEMO_ACCOUNTS=true` on a demo server. Never on a customer's site.
- A screen lists the permissions that open it in `needs` (`src/lib/screens.ts`; any one is enough). That only tidies the
  menu: the backend checks every call.

## The menu

Favourites, then modules under group headings (Money, Operations...; `group` in `screens.ts`, shown from 7 modules up), then
sections, then screens. Modules and sections fold; any number may be open and it stays as the user left it. Sections start folded
in modules with more than 10 screens. The star on a screen pins it (20 at most). The menu collapses to icons (button or Ctrl+B)
with each submenu beside its icon; Ctrl+K finds any screen by name, module or other words (`find` in `screens.ts`). Which modules, their
order and which entries a client sees come from the backend: `modules/README.md`, "Setting up one client". Screens not built yet
are in `src/lib/planned-screens.ts`: shown in development only (small circle); delete the line when the real one is listed.

## Screens open as tabs

Each screen opens in its own tab under the header and stays alive (React `<Activity>`) while the user works in another, so a
half-filled form is still there on return. An orange dot marks work that is not saved; closing it, or reloading, asks first. Up
to 12 tabs (6 on a phone): one more closes the saved one used longest ago. A reload brings the tabs back, not what was typed.

**A new screen:** write it in `src/screens/...` (default export, client component), list it in `src/lib/screens.ts`. Load data
with `useQuery` + `<QueryState>`, link with `<ScreenLink>`. In a form, call `useScreenTab().setUnsaved(false)` after a save
**succeeded**; put `data-unsaved-ignore` on search and filter forms.

| Path | What |
|---|---|
| `src/app/api/[...path]/route.ts` | BFF: browser → `/api/v1/*` → backend. Only `v1` is forwarded. |
| `src/lib/api/server.ts` | The server's own calls to the backend (the licence); never sent to the browser. |
| `src/lib/api/client.ts` | Browser calls, only through the BFF. |
| `src/lib/api/types.ts` | Names for the generated contract types (`schema.d.ts` is generated). |
| `src/lib/i18n/` | All user-facing text (`msg()`). |
| `src/lib/screens.ts` | **Every screen**: address, title, icon, module. The menu, the tabs and the home page come from it. |
| `src/screens/` | The screens themselves. |
| `src/components/workspace/` | The open screens as tabs. |
| `src/components/ui/` | Our own component set. |
| `src/components/shell/` | Header, side menu, phone menu. |
