// Keep this assignment in a helper called from main.bicep.
// Do not move it into eventhubs.bicep: ingestion depends on Event Hubs outputs, and this
// role depends on the Function App system-assigned identity. Putting both in one module
// would create a circular dependency (Event Hubs <-> ingestion Function).

@description('Event Hubs namespace name (same resource group).')
param eventHubNamespaceName string

@description('Event hub name that receives MQTT-routed telemetry (feeder-telemetry).')
param eventHubName string

@description('Object ID of the principal receiving Event Hubs data.')
param principalId string

@description('Stable role assignment name (GUID).')
param roleAssignmentName string

// Azure Event Hubs Data Receiver
var roleDefinitionId = 'a638d3c7-ab3a-418d-83e6-5f17a39d4fde'

resource eventHubNamespace 'Microsoft.EventHub/namespaces@2024-01-01' existing = {
  name: eventHubNamespaceName
}

resource eventHub 'Microsoft.EventHub/namespaces/eventhubs@2024-01-01' existing = {
  parent: eventHubNamespace
  name: eventHubName
}

resource assignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: roleAssignmentName
  scope: eventHub
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roleDefinitionId)
    principalId: principalId
    principalType: 'ServicePrincipal'
  }
}
