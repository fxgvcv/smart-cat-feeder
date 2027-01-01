# Feeder.Infrastructure.IntegrationTests

Integration tests with a real SQL Server in Testcontainers.

One container per test collection, image `mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04`. Migrations run once; tables are cleaned between tests.

Docker must be running. MQTT container tests are not in this PR.

Uses xUnit v3 and `Assert` only.

One test enables `EnableRetryOnFailure` and saves through `UnitOfWork` to prove that the explicit transaction is wrapped in the EF Core execution strategy.

Another test uses a strategy that retries any exception and an interceptor that throws on the first save. `UnitOfWork` must succeed on the second attempt with both readings stored, which requires `FlushPendingAsync` to skip keys already tracked from the failed attempt.
