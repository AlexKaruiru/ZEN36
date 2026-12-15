---
paths:
  - "references/**"
---

# references/ rules

- **Read only.** Never edit, format, delete or move files here (settings.json also blocks edits).
- **Never copy code from here into ZEN36.** Many repos are GPL/AGPL (e.g. ERPNext, iDempiere, idurar); each
  licence is in `references/SOURCES.md`. Even for permissive ones, describe the idea in our own words and write our own code.
- **Don't sweep it from the main session.** It holds ~56k files. Delegate to the `reference-scout` agent and
  ask a narrow question ("how does ERPNext reverse a posted journal?"). It returns file:line and a summary.
- Good starting points:
  - Double entry, ledgers: `banking/ledger`, `banking/fineract`, `erp-other/erpnext` (accounts module)
  - .NET ERP shape: `accountgo`
  - Modular monolith: `architecture-dotnet/modular-monolith-with-ddd`, `architecture-java/spring-modulith*`
  - Clean architecture template: `architecture-dotnet/CleanArchitecture`
  - Payroll/HR: `erp-other/hrms`
  - Admin UI patterns: `erp-react/react-admin`, `erp-react/shadcn-admin`
