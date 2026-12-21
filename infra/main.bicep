targetScope = 'resourceGroup'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Short lowercase prefix for resource names (letters/numbers, keep under ~10 chars).')
@minLength(2)
@maxLength(12)
param namePrefix string = 'feeder'

@description('Environment name tag (dev, prod, …).')
@allowed([
  'dev'
  'prod'
])
param environmentName string = 'dev'

@description('Microsoft Entra admin login display name for Azure SQL (AAD-only auth).')
param sqlEntraAdminLogin string

@description('Microsoft Entra admin object ID for Azure SQL.')
param sqlEntraAdminObjectId string

@description('Entra admin principal type for Azure SQL.')
@allowed([
  'User'
  'Group'
  'Application'
])
param sqlEntraAdminPrincipalType string = 'User'

@description('Use Azure SQL free monthly limits when available.')
param sqlUseFreeLimit bool = true

@description('Container image for the MCP Container App (placeholder until Feeder.Mcp is published).')
param mcpImage string = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

@description('Event Hubs SKU (Basic is enough for portfolio/dev).')
@allowed([
  'Basic'
  'Standard'
])
param eventHubsSkuName string = 'Basic'

var tags = {
  project: 'smart-cat-feeder'
  environment: environmentName
  managedBy: 'bicep'
}

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: {
    location: location
    namePrefix: namePrefix
    tags: tags
  }
}

module eventhubs 'modules/eventhubs.bicep' = {
  name: 'eventhubs'
  params: {
    location: location
    namePrefix: namePrefix
    tags: tags
    skuName: eventHubsSkuName
  }
}

module eventgrid 'modules/eventgrid.bicep' = {
  name: 'eventgrid'
  params: {
    location: location
    namePrefix: namePrefix
    tags: tags
    eventHubResourceId: eventhubs.outputs.eventHubId
  }
}

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    location: location
    namePrefix: namePrefix
    tags: tags
    entraAdminLogin: sqlEntraAdminLogin
    entraAdminObjectId: sqlEntraAdminObjectId
    entraAdminPrincipalType: sqlEntraAdminPrincipalType
    useFreeLimit: sqlUseFreeLimit
  }
}

module ingestion 'modules/function-app.bicep' = {
  name: 'function-ingestion'
  params: {
    location: location
    namePrefix: namePrefix
    role: 'ingestion'
    tags: tags
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    logAnalyticsWorkspaceId: monitoring.outputs.logAnalyticsWorkspaceId
    additionalAppSettings: [
      {
        name: 'EventHubConnection__fullyQualifiedNamespace'
        value: eventhubs.outputs.fullyQualifiedNamespace
      }
      {
        name: 'EventHubConnection__credential'
        value: 'managedidentity'
      }
      {
        name: 'ConnectionStrings__FeederSql'
        value: 'Server=tcp:${sql.outputs.fullyQualifiedDomainName},1433;Initial Catalog=${sql.outputs.databaseName};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;Authentication=Active Directory Managed Identity;'
      }
    ]
  }
}

module commands 'modules/function-app.bicep' = {
  name: 'function-commands'
  params: {
    location: location
    namePrefix: namePrefix
    role: 'commands'
    tags: tags
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    logAnalyticsWorkspaceId: monitoring.outputs.logAnalyticsWorkspaceId
    additionalAppSettings: [
      {
        name: 'EventGrid__MqttHostname'
        value: eventgrid.outputs.mqttHostname
      }
      {
        name: 'EventGrid__MqttPort'
        value: string(eventgrid.outputs.mqttPort)
      }
      {
        name: 'Sql__ConnectionString'
        value: sql.outputs.adoNetConnectionString
      }
    ]
  }
}

module containerapps 'modules/containerapps.bicep' = {
  name: 'containerapps'
  params: {
    location: location
    namePrefix: namePrefix
    tags: tags
    logAnalyticsWorkspaceId: monitoring.outputs.logAnalyticsWorkspaceId
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    mcpImage: mcpImage
    extraEnv: [
      {
        name: 'Sql__ConnectionString'
        value: sql.outputs.adoNetConnectionString
      }
      {
        name: 'Commands__BaseUrl'
        value: 'https://${commands.outputs.functionAppHostName}'
      }
    ]
  }
}

// Ingestion Function reads from Event Hubs via managed identity.
module ingestionEventHubsReceiver 'modules/rbac-eventhubs-data-receiver.bicep' = {
  name: 'rbac-ingestion-eh-receiver'
  params: {
    eventHubNamespaceName: eventhubs.outputs.namespaceName
    eventHubName: eventhubs.outputs.eventHubName
    principalId: ingestion.outputs.principalId
    roleAssignmentName: guid(resourceGroup().id, 'ingestion', 'eh-receiver')
  }
}

output resourceGroup string = resourceGroup().name
output location string = location
output environmentName string = environmentName
output mqttHostname string = eventgrid.outputs.mqttHostname
output mqttPort int = eventgrid.outputs.mqttPort
output eventHubNamespace string = eventhubs.outputs.namespaceName
output eventHubName string = eventhubs.outputs.eventHubName
output sqlServerFqdn string = sql.outputs.fullyQualifiedDomainName
output sqlDatabaseName string = sql.outputs.databaseName
output sqlServerPrincipalId string = sql.outputs.serverPrincipalId
output sqlServerName string = sql.outputs.serverName
output ingestionFunctionAppName string = ingestion.outputs.functionAppName
output ingestionPrincipalId string = ingestion.outputs.principalId
output commandsFunctionAppName string = commands.outputs.functionAppName
output commandsPrincipalId string = commands.outputs.principalId
output mcpContainerAppName string = containerapps.outputs.containerAppName
output mcpPrincipalId string = containerapps.outputs.principalId
output mcpFqdn string = containerapps.outputs.fqdn
output appInsightsName string = monitoring.outputs.appInsightsName
