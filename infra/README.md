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
| Functions | Flex Consumption `FC1`, .NET 10 isolated | System-assigned MI; identity-based host storage |
| MCP image | `mcr.microsoft.com/dotnet/samples:aspnetapp` | Replace when Feeder.Mcp is published |
| Container Apps logs | Azure Monitor destination | Diagnostic settings on the environment send `ContainerAppConsoleLogs` and `ContainerAppSystemLogs` to Log Analytics. Records land in those standard Azure Monitor tables (no `_CL` suffix). No Log Analytics shared key is passed through module outputs or Container Apps parameters. |

## Managed identity

- Event Grid namespace → Event Grid Data Sender on the custom route topic
- Ingestion Function → Event Hubs Data Receiver on `feeder-telemetry` (helper module; not inside `eventhubs.bicep`)
- Each Function App → Storage Blob Data Owner and Storage Table Data Contributor on its storage account (`allowSharedKeyAccess: false`)
- SQL access for Functions/MCP is **not** Azure RBAC. Connection strings use `Authentication=Active Directory Default`. After deploy, run [`db/migrations/002-entra-managed-identity-users.sql`](../db/migrations/002-entra-managed-identity-users.sql) (`CREATE USER … FROM EXTERNAL PROVIDER`).

## Permissions matrix

Azure RBAC assigned by this IaC. Each Function’s storage roles are scoped to that Function’s own storage account.

| Identity | Role | Scope | Where created | Why |
|---|---|---|---|---|
| Event Grid namespace (system-assigned) | Event Grid Data Sender | Custom MQTT routing topic (`{prefix}-egt-mqtt`) | `modules/eventgrid.bicep` | Namespace routing writes CloudEvents to the custom topic. Event Hubs delivery today is the custom-topic event subscription, so the namespace MI does **not** get Event Hubs Data Sender. |
| Ingestion Function (system-assigned) | Azure Event Hubs Data Receiver | Event hub `feeder-telemetry` | `modules/rbac-eventhubs-data-receiver.bicep` (from `main.bicep`) | Event Hubs trigger on ingestion. Scoped to the hub, not the whole namespace. Helper stays out of `eventhubs.bicep` to avoid a cycle with the Function identity. |
| Ingestion Function (system-assigned) | Storage Blob Data Owner | Ingestion storage account | `modules/function-app.bicep` | **Kept.** Flex Consumption host: Blob deploy package, function keys, and Event Hubs trigger checkpoints. |
| Ingestion Function (system-assigned) | Storage Table Data Contributor | Ingestion storage account | `modules/function-app.bicep` | **Kept.** Runtime writes diagnostic events to Table Storage (warning AZFD0003); without it, startup-failure diagnostics are lost. |
| Ingestion Function (system-assigned) | Storage Queue Data Contributor | Ingestion storage account | Not assigned | **Removed.** No trigger uses a queue: HTTP does not use storage and Event Hubs stores checkpoints in Blob. Restore if a Queue trigger, event-based Blob trigger, or Durable Functions is added. |
| Commands Function (system-assigned) | Storage Blob Data Owner | Commands storage account | `modules/function-app.bicep` | **Kept.** Flex Consumption host: Blob deploy package, function keys, and Event Hubs trigger checkpoints. |
| Commands Function (system-assigned) | Storage Table Data Contributor | Commands storage account | `modules/function-app.bicep` | **Kept.** Runtime writes diagnostic events to Table Storage (warning AZFD0003); without it, startup-failure diagnostics are lost. |
| Commands Function (system-assigned) | Storage Queue Data Contributor | Commands storage account | Not assigned | **Removed.** No trigger uses a queue: HTTP does not use storage and Event Hubs stores checkpoints in Blob. Restore if a Queue trigger, event-based Blob trigger, or Durable Functions is added. |
| MCP Container App (system-assigned) | *(none in this IaC)* | — | — | System-assigned identity is created for SQL Entra auth. No Azure RBAC role is assigned: SQL uses database roles, and App Insights uses a connection string. Container logs use Azure Monitor diagnostic settings (workspace resource ID), not a Log Analytics shared key. |
| SQL Server (system-assigned) | *(no Azure RBAC in this IaC)* | — | Identity enabled in `modules/sql.bicep` | The server identity must resolve Entra principals for `CREATE USER … FROM EXTERNAL PROVIDER`. Grant **Directory Readers** (or equivalent Graph permission) after deploy; that grant is not in Bicep. |

Sources:

- https://learn.microsoft.com/azure/azure-functions/storage-considerations
- https://learn.microsoft.com/azure/azure-functions/errors-diagnostics/diagnostic-events/azfd0003

### SQL data access

Database roles granted by [`db/migrations/002-entra-managed-identity-users.sql`](../db/migrations/002-entra-managed-identity-users.sql) after `CREATE USER … FROM EXTERNAL PROVIDER`. MCP is read-only.

| Identity | Database roles | Why |
|---|---|---|
| Ingestion Function | `db_datareader`, `db_datawriter` | Ingestion writes interpreted telemetry and reads current state. |
| Commands Function | `db_datareader`, `db_datawriter` | Commands may persist tare request state. |
| MCP Container App | `db_datareader` only | MCP queries are read-only; tare goes through the Commands Function HTTP API. |

### MQTT authorization

Event Grid MQTT access control is not Azure RBAC. Bindings use client groups, topic spaces, and Publisher/Subscriber permissions. See [`modules/eventgrid.README.md`](modules/eventgrid.README.md).

| Client group | Permission | Topic space | Topic templates |
|---|---|---|---|
| `devices` (`attributes.role = "device"`) | Publisher | `device-uplink` | `feeder/${client.authenticationName}/telemetry`, `…/status`, `…/cmd/tare/result` |
| `devices` | Subscriber | `device-downlink` | `feeder/${client.authenticationName}/cmd/#` |
| `commands` (`attributes.role = "commands"`) | Publisher | `commands-publish` | `feeder/+/cmd/tare` |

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

## Accepted IaC findings

These Snyk IaC findings are accepted in [`.snyk`](../.snyk) until 2027-12-25. SQL extended auditing (`SNYK-CC-TF-167`) is left unchanged and is planned for Slice 6.

| Rule id | Title | Path | Reason |
|---|---|---|---|
| SNYK-CC-AZURE-618 | Use two or more App Service Plan instances | `modules/function-app.json` | Flex Consumption has no fixed instance count; scaling is automatic. |
| SNYK-CC-AZURE-649 | Storage Account geo-replication disabled | `modules/function-app.json` | The Functions storage only holds the deployment package and Event Hubs checkpoints; losing it means redelivery, which ingestion handles idempotently. GRS is not worth the cost. |
| SNYK-CC-TF-162 | App Service mutual TLS disabled | `modules/function-app.json` | No HTTP endpoints on ingestion; commands Function auth is decided in Slice 4. |
