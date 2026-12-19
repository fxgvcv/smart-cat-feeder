# infra/

Infrastructure as code in **Bicep** for the Smart Cat Feeder Azure footprint.

## Layout

```
infra/
  main.bicep                 # Orchestrates modules + RBAC wiring
  modules/
    monitoring.bicep
    eventhubs.bicep
    eventgrid.bicep          # MQTT broker; see eventgrid.README.md
    eventgrid.README.md      # Routing, MQTT authz, cert pending step
    function-app.bicep       # Used twice (ingestion + commands); Flex Consumption
    sql.bicep
    containerapps.bicep
    rbac-eventhubs-data-receiver.bicep
    README.md
  params/
    dev.bicepparam
    prod.bicepparam
    README.md
```

There is no `roles.bicep`. Role assignments live next to the resource that owns them, plus the Event Hubs receiver helper used from `main.bicep`.

## What gets provisioned

| Concern | Azure resources |
|---|---|
| Monitoring | Log Analytics + Application Insights |
| Buffer | Event Hubs namespace + `feeder-telemetry` hub |
| MQTT | Event Grid Namespace (MQTT) → custom topic → Event Hub subscription |
| Data | Azure SQL serverless (Entra-only auth, free-limit friendly) |
| Ingestion | Linux Flex Consumption Function App + storage + plan (`FC1`) |
| Commands | Second Function App instance (same module) |
| MCP | Container Apps environment + app (placeholder image) |

## Defaults / assumptions

| Setting | Default | Notes |
|---|---|---|
| Region | `eastus` (params) | Must be a Flex Consumption region |
| Event Grid MQTT | `Microsoft.EventGrid/namespaces` Standard | Topic spaces enabled |
| Event Hubs | Basic (dev) / Standard (prod) | `disableLocalAuth: true` (MI only) |
| SQL | `GP_S_Gen5_1` serverless | `useFreeLimit: true`, auto-pause 60 min |
| Functions | Flex Consumption `FC1`, .NET 8 isolated | System-assigned MI; identity-based host storage |
| MCP image | `mcr.microsoft.com/dotnet/samples:aspnetapp` | Replace when Feeder.Mcp is published |

## Managed identity

- Event Grid namespace → Event Grid Data Sender on the custom route topic
- Ingestion Function → Event Hubs Data Receiver
- Each Function App → Storage Blob Data Owner, Storage Queue Data Contributor, Storage Table Data Contributor on its storage account (`allowSharedKeyAccess: false`)
- SQL access for Functions/MCP is **not** Azure RBAC. Connection strings use `Authentication=Active Directory Default`. After deploy, run [`db/migrations/002-entra-managed-identity-users.sql`](../db/migrations/002-entra-managed-identity-users.sql) (`CREATE USER … FROM EXTERNAL PROVIDER`).

## Pending: MQTT certificates

AsyncAPI describes X.509 MQTT auth, but this IaC does **not** register a CA or MQTT clients, and the Commands Function has **no** certificate configuration. That stays pending until Key Vault (or equivalent) can hold certs without committing them. See [`modules/eventgrid.README.md`](modules/eventgrid.README.md).

## Validate locally

```bash
# Azure CLI + bicep, or standalone bicep binary:
az bicep build --file infra/main.bicep
# or
bicep build infra/main.bicep
```

Do not run `az deployment` unless an explicit deploy task asks for it.

## MQTT routing

See [`modules/eventgrid.README.md`](modules/eventgrid.README.md). Short version: Bicep wires MQTT → custom Event Grid topic → Event Hubs push subscription. Namespace-topic routing needs a two-step update and is documented there as a follow-up.
