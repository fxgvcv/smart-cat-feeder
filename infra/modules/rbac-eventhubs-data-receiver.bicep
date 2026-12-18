@description('Event Hubs namespace name (same resource group).')
param eventHubNamespaceName string

@description('Object ID of the principal receiving Event Hubs data.')
param principalId string

@description('Stable role assignment name (GUID).')
param roleAssignmentName string

// Azure Event Hubs Data Receiver
var roleDefinitionId = 'a638d3c7-ab3a-418d-83e6-5f17a39d4fde'

resource eventHubNamespace 'Microsoft.EventHub/namespaces@2024-01-01' existing = {
  name: eventHubNamespaceName
}

resource assignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: roleAssignmentName
  scope: eventHubNamespace
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roleDefinitionId)
    principalId: principalId
    principalType: 'ServicePrincipal'
  }
}
