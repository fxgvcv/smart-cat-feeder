# infra/params/

Bicep parameter files per environment.

| File | Environment |
|---|---|
| `dev.bicepparam` | Local / portfolio development |
| `prod.bicepparam` | Production-like settings (Standard Event Hubs, shorter name prefix) |

## Before deploy

1. Set `sqlEntraAdminLogin` and `sqlEntraAdminObjectId` to a real Entra user or group you control.
2. Optionally change `location` (default `eastus`) and `namePrefix`. Prefer a region that supports Flex Consumption (`FC1`).
3. Do **not** commit secrets, connection strings, or certificates here.

## After deploy (not part of Bicep)

1. MQTT: register CA/clients; Commands Function certificate config is still pending (Key Vault).
2. SQL: Directory Readers on the SQL server identity, then `db/migrations/002-entra-managed-identity-users.sql`.

Example (not run in this phase):

```bash
az deployment group create \
  --resource-group <rg> \
  --template-file infra/main.bicep \
  --parameters infra/params/dev.bicepparam
```
