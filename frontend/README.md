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

## Shared pieces: look here before writing one

| Need | Use |
|---|---|
| A list | `DataTable`; long ones with `fromServer` ("Show more", the server filters) |
| Filters above it | `SearchInput` (`delay` when the server searches), `DateRange`; `PeriodPicker` when a period has a name ("Last year", `lib/ranges.ts`) |
| A report or a table by month, with headings and totals | `StatementTable` |
| The details of one record | `Facts`, `StatusBadge`; `useScreenTab().setTitle("Journal 6")` names its tab |
| A dialog that calls the backend, with fields or just a question | `ActionDialog`: busy, refused, reload of other tabs, `disabled` until it can be sent |
| A button only some may use | `useCan("fin.journals.reverse")` |
| Loading / failed / data | `QueryState`; an error as text: `toProblem` + `ProblemMessage` |
| A form on a page | `useSubmit` (busy, refused), `CardFooter` for its buttons, `AmountInput` read with `parseAmount` |
| Choosing from a long list | `Combobox` (type part of the name or code; `onSearch` when the server searches, e.g. patients); `Select` for a short one |
| Choosing a person or a code from a module's "choices" | `PersonSelect`, `ChoiceSelect` (`components/choice-select.tsx`) |
| Free text that offers what was used before | `SuggestInput` |
| Files on a record (contract, order, employee...) | `<Attachments record={{ module, recordType, recordId }} />` (`components/documents/attachments.tsx`); shows nothing without Documents. Add its page to `recordPages` (`screens/edms/shared.tsx`) |
| Choosing or dropping a file | `FileInput` in a `Field`; send it with `upload` (`lib/api/client.ts`) |
| Showing or downloading a stored file | `FileButtons` (`components/documents/stored-file.tsx`) |
| Which part of a list to show | `ViewSelect` (`components/view-select.tsx`) |
| A record that needs a second person | `ApprovalActions` (approve, reject, "someone else must"; `remarksOnApprove={false}` where the API keeps no remarks), `approvalFacts`; for set-up and budgets, which can be corrected, `ChangeApproval` (with send back) and `changeFacts` |
| An account, tax code, currency | `AccountSelect`, `useTaxCodes`, `useCurrencies` (`components/ledger/pickers`) |
| A customer or supplier | `PartySelect`, `PartyLink`, `useParties` with `side={receivables}` or `side={payables}` (`components/ledger/trade`) |
| A receivables or payables screen | One set in `src/screens/ledger/trade/` for both; what differs is in the `Side` (`components/ledger/trade`) and the `ar.*` / `ap.*` texts |
| A bank account | `BankSelect` (`except` for the other side of a transfer), `BankLink`, `useBankAccounts` (`components/ledger/bank`) |
| A CSV file or cells pasted from a spreadsheet | `parseDelimited`, `columnsOf` (find columns by name), `readSigned` (amounts) (`lib/delimited`); see `screens/ledger/bank/import-dialog` for a preview before sending |
| Adding and removing lines in a form | `AddLine`, `RemoveLine` (`components/line-buttons`) |
| Invoice, bill or order lines | `DocumentLines` (lines, tax, totals; `target` for a stock item instead of an account), `Totals` |
| Part of an order: received, delivered, invoiced | `QuantityLines` (`components/orders`) |
| Choosing a warehouse, a stock item or account | `WarehouseSelect`, `ItemSelect`, `ItemOrAccountSelect`, `StockAccountSelect` (names only, for people without the ledger) (`components/inventory/pickers.tsx`) |
| Part of an order: received, delivered or invoiced now | `OrderEntry` (`components/orders/order-entry.tsx`) |
| Closing or cancelling an order | `EndOrder` (`components/orders/end-order.tsx`) |
| A set-up record that is switched off instead of deleted | `ActiveBadge`, `SetActiveDialog` (`components/active-status.tsx`) |
| A short list of set-up records with a dialog to add or change, and removing | `SetupList` (`components/setup-list.tsx`) |
| Something to fill in beside every name (marks, a register) | `EntryTable` (`components/entry-table.tsx`) |
| One of a few choices, all in view | `Segmented` (`components/ui`) |
| A week with lessons, shifts or bookings | `WeekGrid` (`components/week-grid.tsx`) |
| A quantity with − and + | `QuantityInput` (`components/ui`) |
| A month and year | `MonthInput` (`components/ui`), gives the first day of the month |
| Choosing a ledger account from any list of accounts | `AccountCodeSelect` (`components/ledger/account-select.tsx`) |
| An approved document that stock or the ledger refused | `PostingBadge`, `PostingAlert`, `PostAgain` (`components/posting.tsx`) |
| Records that become one journal once approved (assets, payroll) | `posting`, `toastSaved`, `ViewSelect` + `views` (`components/journal-records.tsx`) |
| Which invoices or bills the money pays | `AllocationTable` ("Pay oldest first") |
| Who owes what, by age | `AgingTable` |
| A link to a record | `JournalLink`, `PartyLink`; else `TextLink` with `ScreenLink` |
| What a change adds and takes away | `ChangeBadges` (now, next) |
| Permissions: ticking them, or their names | `PermissionPicker` (`components/settings`), `lib/permissions.ts`. A new permission needs its `perm.*` text; a test says when one is missing |
| A first password for someone else | `TemporaryPassword` (typed or made up) |
| Rows under each other: branches, folders | `toTree` (`lib/tree.ts`) + `TreeList` |
| Only for clients with branches | `useWorkspace().access?.branches` |
| Dates and money | `lib/format.ts`; a day is text ("2026-12-23"), never a `Date` in the user's time zone |

Something a second screen would need becomes a component here: general ones in `components/ui` (and on `/design`), those of one
module in `components/<module>`.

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
are in `src/lib/planned-screens.ts`: shown in development only (small circle); delete the line when the real one is listed. A screen outside the menu ("New invoice") is found only
where the list above it in the address is offered.

## Screens open as tabs

Each screen opens in its own tab under the header and stays alive (React `<Activity>`) while the user works in another, so a
half-filled form is still there on return. An orange dot marks work that is not saved; closing it, or reloading, asks first. Up
to 12 tabs (6 on a phone): one more closes the saved one used longest ago. A reload brings the tabs back, not what was typed.

**A new screen:** write it in `src/screens/<module>/<area>/` (default export, client component), its calls in
`src/lib/api/<module>/`, list it in `src/lib/screens.ts`. Load data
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
| `src/screens/` | The screens themselves, one folder per module as in the menu (`ledger/general`, `ledger/bank`...); only app-wide ones lie outside. |
| `src/components/workspace/` | The open screens as tabs. |
| `src/components/ui/` | Our own component set. |
| `src/components/shell/` | Header, side menu, phone menu. |
