---
name: zen-add-endpoint
description: Add or change a ZEN36 API endpoint contract-first - OpenAPI, .NET DTO, validator, service, thin controller, frontend types and page, tests. Use when the user asks for a new API call, screen data, or a change to a request/response shape.
---

# /zen-add-endpoint <module> <what>

Order matters: contract → backend → frontend. Copy the Ledger's journal endpoint as the pattern
(`JournalsController`, `JournalService`, `JournalDtos`, `RequestValidators`).

1. **Contract** `contracts/openapi.yaml`: path under `/api/v1/<module>/...`, `operationId`, request/response
   schemas named exactly like the C# records (`XxxDto`, `XxxRequest`), camelCase fields, errors as
   `#/components/responses/Problem`. Pick status codes: 201 create, 400 validation, 404, 409 conflict, 422 rule.
2. **DTOs** `Application/Dtos/`: `sealed record`s that match the schema field for field. Hand mapping in
   `<Module>Mappings` (`ToDto()`); never return entities.
3. **Validator** `Application/Validators/`: FluentValidation for shape only (lengths, required, ranges).
   Business rules stay in the Domain.
4. **Service** `Application/Services/` + its interface in `Application/Interfaces/`: validate → load →
   call the domain → save (inside `InTransactionAsync` when it allocates numbers or touches several rows) →
   return `Result<Dto>`. Inject `IClock`/`ICurrentUser` instead of `DateTime.Now`/statics. Register it in
   `<Module>Module.Register`.
5. **Controller** `Api/Controllers/`: inherits `ApiControllerBase`, one service call,
   `result.IsSuccess ? Ok/Created(...) : ToProblem(result.Error)`. Nothing else.
6. **Tests:** unit test for any new domain rule; an integration test for the HTTP round trip
   (`tests/Zen36.IntegrationTests/`, needs Docker: may only run on another PC → note it in `docs/TEST_LOG.md`).
7. **Frontend** (if a screen uses it): add the alias in `frontend/src/lib/api/types.ts`; server reads in
   `lib/api/server.ts`, browser writes in `lib/api/client.ts` (through the BFF); text in `lib/i18n/en.json`;
   errors through `<ProblemMessage>`; module pages wrapped in `<ModuleGuard code="...">`.
   npm may be blocked on this PC: then write it carefully and log "frontend not built" in `docs/TEST_LOG.md`.
8. `.\tools\zen.ps1 build` + `.\tools\zen.ps1 test`, then ask `contract-checker` to compare the contract with
   the DTOs and frontend types. Report; don't commit.
