# db/migrations/

Azure SQL (serverless) schema notes and identity scripts.

## Responsibility

Document tables used by ingestion and MCP queries, plus Entra users for workload identities.

## What belongs here

- Schema notes for readings, meals, refills, detector state, devices, tare requests, and so on
- Indexes aligned with Application queries
- `002-entra-managed-identity-users.sql` — creates SQL users `FROM EXTERNAL PROVIDER` for ingestion, commands, and MCP

EF Core owns the table schema. The initial migration `InitialCreate` lives in `src/Feeder.Infrastructure/Persistence/Migrations/`. Apply it with `dotnet ef database update` against the Infrastructure project.

## Managed identity users

SQL login is Entra-only. After Bicep deploy:

1. Grant the SQL server managed identity **Directory Readers** (or equivalent Graph permission) so `CREATE USER … FROM EXTERNAL PROVIDER` can resolve Function / MCP identities.
2. Substitute the three app names in [`002-entra-managed-identity-users.sql`](002-entra-managed-identity-users.sql) and run it as the Entra SQL admin on database `feeder`.

User names must match the Azure resource names of the Function Apps and the MCP Container App (system-assigned identity display names).
