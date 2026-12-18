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
    eventgrid.README.md      # Routing limitations / preview notes
    function-app.bicep       # Used twice (ingestion + commands)
    sql.bicep
    containerapps.bicep
    README.md
  params/
    dev.bicepparam
    prod.bicepparam
    README.md
```

## What gets provisioned

| Concern | Azure resources |
|---|---|
| Monitoring | Log Analytics + Application Insights |
| Buffer | Event Hubs namespace + `feeder-telemetry` hub |
| MQTT | Event Grid Namespace (MQTT) → custom topic → Event Hub subscription |
| Data | Azure SQL serverless (Entra-only auth, free-limit friendly) |
| Ingestion | Linux Consumption Function App + storage + plan |
| Commands | Second Function App instance (same module) |
| MCP | Container Apps environment + app (placeholder image) |

## Defaults / assumptions

| Setting | Default | Notes |
|---|---|---|
| Region | `eastus` (params) | Override per environment |
| Event Grid MQTT | `Microsoft.EventGrid/namespaces` Standard | Topic spaces enabled |
| Event Hubs | Basic (dev) / Standard (prod) | `disableLocalAuth: true` (MI only) |
| SQL | `GP_S_Gen5_1` serverless | `useFreeLimit: true`, auto-pause 60 min |
| Functions | Consumption `Y1`, .NET 8 isolated | System-assigned MI |
| MCP image | `mcr.microsoft.com/dotnet/samples:aspnetapp` | Replace when Feeder.Mcp is published |

## Managed identity

- Event Grid namespace → Event Hubs Data Sender (+ Event Grid Data Sender on route topic)
- Ingestion Function → Event Hubs Data Receiver
- SQL access for Functions/MCP: connection strings use `Authentication=Active Directory Default`; create database users for each MI **after** deploy (`CREATE USER … FROM EXTERNAL PROVIDER`)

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
