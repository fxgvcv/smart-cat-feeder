# infra/params/

Bicep parameter files per environment.

| File | Environment |
|---|---|
| `dev.bicepparam` | Local / portfolio development |
| `prod.bicepparam` | Production-like settings (Standard Event Hubs, shorter name prefix) |

## Before deploy

1. Set `sqlEntraAdminLogin` and `sqlEntraAdminObjectId` to a real Entra user or group you control.
2. Optionally change `location` (default `eastus`) and `namePrefix`.
3. Do **not** commit secrets, connection strings, or certificates here.

Example (not run in this phase):

```bash
az deployment group create \
  --resource-group <rg> \
  --template-file infra/main.bicep \
  --parameters infra/params/dev.bicepparam
```
