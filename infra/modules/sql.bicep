@description('Azure region for Azure SQL.')
param location string

@description('Resource name prefix (short, lowercase).')
param namePrefix string

@description('Common tags applied to all resources.')
param tags object = {}

@description('Display name of the Microsoft Entra admin for the SQL server (user or group).')
param entraAdminLogin string

@description('Object ID of the Microsoft Entra admin for the SQL server.')
param entraAdminObjectId string

@description('Entra admin principal type.')
@allowed([
  'User'
  'Group'
  'Application'
])
param entraAdminPrincipalType string = 'User'

@description('SQL database name.')
param databaseName string = 'feeder'

@description('Use the Azure SQL free monthly limits when available (serverless).')
param useFreeLimit bool = true

@description('Auto-pause delay in minutes for serverless (60–10080). -1 disables pause.')
param autoPauseDelayMinutes int = 60

@description('Minimum vCores for serverless as a JSON number string (for example 0.5).')
param minCapacity string = '0.5'

@description('Allow Azure services and resources to access this server.')
param allowAzureServices bool = true

var serverName = '${namePrefix}-sql'
var freeLimitExhaustionBehavior = 'AutoPause'

resource sqlServer 'Microsoft.Sql/servers@2024-05-01-preview' = {
  name: serverName
  location: location
  tags: tags
  // Required so CREATE USER … FROM EXTERNAL PROVIDER can resolve Entra principals.
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    version: '12.0'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: entraAdminLogin
      sid: entraAdminObjectId
      tenantId: tenant().tenantId
      principalType: entraAdminPrincipalType
    }
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2024-05-01-preview' = {
  parent: sqlServer
  name: databaseName
  location: location
  tags: tags
  sku: {
    name: 'GP_S_Gen5_1'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 1
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
    maxSizeBytes: 34359738368 // 32 GB — aligns with free-offer storage cap
    autoPauseDelay: autoPauseDelayMinutes
    minCapacity: json(minCapacity)
    zoneRedundant: false
    useFreeLimit: useFreeLimit
    freeLimitExhaustionBehavior: freeLimitExhaustionBehavior
  }
}

resource allowAzureServicesFirewall 'Microsoft.Sql/servers/firewallRules@2024-05-01-preview' = if (allowAzureServices) {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

output serverId string = sqlServer.id
output serverName string = sqlServer.name
output serverPrincipalId string = sqlServer.identity.principalId
output fullyQualifiedDomainName string = sqlServer.properties.fullyQualifiedDomainName
output databaseId string = sqlDatabase.id
output databaseName string = sqlDatabase.name
output adoNetConnectionString string = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabase.name};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;Authentication=Active Directory Default;'
