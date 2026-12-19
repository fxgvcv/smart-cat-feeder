# infra/modules/

Bicep modules — one file per Azure concern. Orchestrated by [`../main.bicep`](../main.bicep).

| Module | File | Purpose |
|---|---|---|
| eventgrid | `eventgrid.bicep` | Event Grid Namespace MQTT broker + route to Event Hubs (via custom topic). See [`eventgrid.README.md`](eventgrid.README.md) for routing limits, MQTT authz, and the pending certificate step. |
| eventhubs | `eventhubs.bicep` | Event Hubs namespace + hub + ingestion consumer group |
| function-app | `function-app.bicep` | Reusable Linux Flex Consumption Function App (.NET isolated). Used twice: ingestion + commands |
| sql | `sql.bicep` | Azure SQL server (Entra-only, system-assigned MI) + serverless GP database (free-limit friendly) |
| containerapps | `containerapps.bicep` | Container Apps environment + MCP app (placeholder image) |
| monitoring | `monitoring.bicep` | Log Analytics workspace + Application Insights |
| rbac (helper) | `rbac-eventhubs-data-receiver.bicep` | Assigns Event Hubs Data Receiver on the `feeder-telemetry` hub. Called from `main.bicep` so ingestion outputs and the Function identity do not cycle with `eventhubs.bicep`. |

There is no `roles.bicep`. Storage role assignments for each Function identity live in `function-app.bicep`. Event Grid Data Sender on the route topic lives in `eventgrid.bicep`.

## Security notes

- Prefer **system-assigned managed identity** on Functions, Container Apps, the Event Grid namespace, and the SQL server.
- Parameter files must not contain secrets. SQL uses Entra admin IDs (not SQL passwords).
- Flex Consumption uses blob deployment storage and `AzureWebJobsStorage__accountName` / `__credential=managedidentity`. Storage accounts set `allowSharedKeyAccess: false`.
- MQTT device/CA certificates and the Commands Function client certificate are **not** in this IaC. Registration is pending until Key Vault lands.
- SQL database users for Function/MCP identities are created after deploy with [`db/migrations/002-entra-managed-identity-users.sql`](../../db/migrations/002-entra-managed-identity-users.sql).
