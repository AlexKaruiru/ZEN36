# backends/java

Java 25 LTS + Spring Boot 4.2 + Spring Modulith 2.2 + Spring Data JPA (Hibernate, `ddl-auto=validate`). Same database,
same routes, same JSON and error codes as `backends/dotnet`. Ported, level with .NET on 2026-12-29 (705 of the 705
routes): the SQL migration runner; identity (sign-in, users, roles, maker-checker, organisation units, company details,
settings that apply without a restart, notifications, the waiting list, mail to a folder, demo users); the client's modules and
menu; and the whole ledger with credit and debit notes, refunds, use of credit and correcting what waits; fixed assets; tax; inventory; procurement; sales; point of sale; HR and payroll; CRM; projects; the bank back-office; legal; staff tickets; documents; reporting; healthcare; and education. What .NET
has and Java does not is in `.claude/notes/STATE.md`, "Gap register". With the same `zen36.auth.signing-key-path` PEM as .NET
`Auth:SigningKeyPath`, tokens work on both backends.

| .NET | Java |
|---|---|
| `Zen36.Host` | `com.zen36.Zen36Application` |
| `Zen36.SharedKernel` | `com.zen36.sharedkernel` (open module) |
| `Zen36.Modules.Ledger` | `com.zen36.ledger` (`domain/ application/ infrastructure/ api/`) |
| `Ledger.Contracts` | `com.zen36.ledger.contracts` (`@NamedInterface`) |
| `Zen36.ArchitectureTests` (NetArchTest) | `ModularityTests` (Spring Modulith `verify()`) |
| EF Core + Npgsql | Spring Data JPA / Hibernate + PostgreSQL driver |
| `AuditSaveChangesInterceptor` | `AuditLog` (Hibernate listener) |
| `Approvals`, `Iam`, `Ledger`, `Mail`, `Notifications`, `Menu` settings | `zen36.approvals.*`, `zen36.iam.*`, `zen36.ledger.*`, `zen36.mail.*`, `zen36.notifications.*`, `zen36.menu.*` (kebab-case) |
| `IOptionsMonitor<T>` + `SettingOverrides` | `Live<T>` + `SettingOverrides` (changed settings apply at once) |
| `IModule.Settings`, `.ApprovalNotices` | a `ModuleParts` bean per module |
| background workers | `identity/application/Workers` (`zen36.workers.enabled=false`: none) |
| `SqlMigrator` | `SqlMigrator` (same files, history table and checksums; not Flyway, so both backends can continue each other's databases) |

## Build, test, run (from `backends/java`)

Needs only JDK 25: `mvnw` downloads Maven 3.9.12 itself from Maven Central.

```powershell
.\mvnw.cmd verify
```

Runs the architecture tests and the API tests, three classes at a time (in memory with MockMvc, each test class gets its own
throw-away `zen36_test_java_<id>` database, dropped afterwards). The database server comes from the git-ignored
`application-local.yml` (or `ZEN36_TEST_PG_URL`, `_USER`, `_PASSWORD`); without one the API tests are skipped.

`application-local.yml` (git-ignored, next to `pom.xml`):

```yaml
spring:
  datasource:
    url: jdbc:postgresql://localhost:5432/zen36_dev
    username: postgres
    password: <password>
zen36:
  database:
    migrate-on-startup: true
  auth:
    dev-mode: true        # like .NET Development: X-Dev-User header (when no Authorization header), every permission
    # signing-key-path: C:/keys/zen36-signing.pem   # optional: same PEM as .NET, so tokens work on both
```

```powershell
.\mvnw.cmd -q package -DskipTests; java -jar target\zen36-backend-0.1.0-SNAPSHOT.jar
```

Only migrations: add `migrate` (and `--zen36.licensing.enabled-modules=fin,hr,...` for more modules).
A module that is not in that list is not loaded at all: no routes, entities or settings (`infrastructure/modularity/SwitchedOn`
has the package and licence code of each).
Demo roles and users (development only, password 123456): `seed-demo` instead of `migrate`. Demo business data comes from
`Zen36.Host seed-demo` in .NET.
Port 5081, so it can run next to the .NET backend (5080) on the same database.

"Unable to establish loopback connection" at the start (seen when the server is started from inside the Claude desktop app):
add `-Djdk.net.unixdomain.tmpdir=target` before `-jar`.

The same screens on this backend: start the frontend with `ZEN36_API_URL=http://localhost:5081`; the menu shows only the modules
this backend has. Only for trials: a client runs on one of the two backends, never both.
