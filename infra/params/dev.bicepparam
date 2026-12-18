using '../main.bicep'

param location = 'eastus'
param namePrefix = 'feederdev'
param environmentName = 'dev'

// Replace with your Entra user/group before deploying.
param sqlEntraAdminLogin = 'REPLACE_WITH_ENTRA_ADMIN_UPN_OR_NAME'
param sqlEntraAdminObjectId = '00000000-0000-0000-0000-000000000000'
param sqlEntraAdminPrincipalType = 'User'

param sqlUseFreeLimit = true
param eventHubsSkuName = 'Basic'
param mcpImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'
