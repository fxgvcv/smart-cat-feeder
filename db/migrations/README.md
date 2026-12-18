# db/migrations/

Azure SQL (serverless) migrations.

## Responsibility

Create and evolve tables and indexes used by ingestion and MCP queries.

## What belongs here

- Schema scripts (readings, meals, refills, devices, tare requests, etc.)
- Indexes aligned with Application queries

Nothing implemented yet. EF Core vs Dapper is still open (see `docs/adr/`).
