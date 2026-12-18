# infra/modules/

Bicep modules — one file per Azure concern. Orchestrated by [`../main.bicep`](../main.bicep).

| Module | File | Purpose |
|---|---|---|
| eventgrid | `eventgrid.bicep` | Event Grid Namespace MQTT broker + route to Event Hubs (via custom topic). See [`eventgrid.README.md`](eventgrid.README.md) for routing limits / preview notes. |
| eventhubs | `eventhubs.bicep` | Event Hubs namespace + hub + ingestion consumer group |
| function-app | `function-app.bicep` | Reusable Linux Consumption Function App (.NET isolated). Used twice: ingestion + commands |
| sql | `sql.bicep` | Azure SQL server (Entra-only) + serverless GP database (free-limit friendly) |
| containerapps | `containerapps.bicep` | Container Apps environment + MCP app (placeholder image) |
| monitoring | `monitoring.bicep` | Log Analytics workspace + Application Insights |
| rbac (helper) | `rbac-eventhubs-data-receiver.bicep` | Assigns Event Hubs Data Receiver to a principal (used by `main.bicep` for ingestion) |

## Security notes

- Prefer **system-assigned managed identity** on Functions, Container Apps, and the Event Grid namespace.
- Parameter files must not contain secrets. SQL uses Entra admin IDs (not SQL passwords).
- Consumption Functions still need a storage account key in `AzureWebJobsStorage` at deploy time (platform limitation). Migrate to identity-based storage when moving to Flex Consumption.
- MQTT device/CA certificates are registered **after** deploy; they are not stored in this repo.
