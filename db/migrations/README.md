# db/migrations/

Azure SQL (serverless) migrations.

## Responsibility

Create and evolve tables and indexes used by ingestion and MCP queries, plus Entra users for workload identities.

## What belongs here

- Schema scripts (readings, meals, refills, devices, tare requests, etc.)
- Indexes aligned with Application queries
- `002-entra-managed-identity-users.sql` — creates SQL users `FROM EXTERNAL PROVIDER` for ingestion, commands, and MCP

Schema scripts are not implemented yet. EF Core vs Dapper is still open (see `docs/adr/`).

## Managed identity users

SQL login is Entra-only. After Bicep deploy:

1. Grant the SQL server managed identity **Directory Readers** (or equivalent Graph permission) so `CREATE USER … FROM EXTERNAL PROVIDER` can resolve Function / MCP identities.
2. Substitute the three app names in [`002-entra-managed-identity-users.sql`](002-entra-managed-identity-users.sql) and run it as the Entra SQL admin on database `feeder`.

User names must match the Azure resource names of the Function Apps and the MCP Container App (system-assigned identity display names).
