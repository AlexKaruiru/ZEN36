# backends/java — shell

Java 25 LTS + Spring Boot 4.2 + Spring Modulith 2.2. **Shell only**: the package layout, the Ledger
contract and a modularity test, so the shape matches `backends/dotnet` from day one. Filled in later (plan.md §0).

| .NET | Java |
|---|---|
| `Zen36.Host` | `com.zen36.Zen36Application` |
| `Zen36.SharedKernel` | `com.zen36.sharedkernel` (open module) |
| `Zen36.Modules.Ledger` | `com.zen36.ledger` (`domain/ application/ infrastructure/ api/`) |
| `Ledger.Contracts` | `com.zen36.ledger.contracts` (`@NamedInterface`) |
| `Zen36.ArchitectureTests` (NetArchTest) | `ModularityTests` (Spring Modulith `verify()`) |
| EF Core + Npgsql | Spring Data JPA + PostgreSQL driver (commented out in `pom.xml` until ported) |
| `SqlMigrator` (runs `db/postgres/migrations`) | **To build:** a small runner with the same contract (`db/postgres/migrations/README.md`), reading the same SQL files from the classpath. Not Flyway: its history table differs, so the two backends couldn't continue each other's databases. Set JPA `ddl-auto=validate`. |

Build (needs JDK 25 + Maven; not available on the first PC): `mvn verify`
Port 5081, so it can run next to the .NET backend (5080) for contract comparison.
