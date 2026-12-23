# contracts/

The one API contract all backends implement (plan.md §4). **Change it here first.**

| File | What |
|---|---|
| `openapi.yaml` | REST API (OpenAPI 3.1). The frontend's types are generated from it (`npm run gen:api` in `frontend/`). |
| `events/` | Integration event schemas between modules (added when the first event exists). |

Rules
- DTO names and fields here = DTO names and fields in .NET and Java. JSON is camelCase.
- Errors are ProblemDetails with a stable `code` (e.g. `ledger.journal_unbalanced`).
- A module that is not licensed has **no routes** (404), not a 403 page.
- Later: a shared contract test suite that runs against both backends (plan.md §13).
