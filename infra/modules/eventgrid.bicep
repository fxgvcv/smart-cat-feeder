@description('Azure region for Event Grid MQTT resources. Must match Event Hubs when using push delivery.')
param location string

@description('Resource name prefix (short, lowercase).')
param namePrefix string

@description('Common tags applied to all resources.')
param tags object = {}

@description('Resource ID of the Event Hub that receives routed MQTT messages (CloudEvents).')
param eventHubResourceId string

@description('Resource ID of the Event Hubs namespace (role assignment scope for Data Sender).')
param eventHubsNamespaceId string

@description('Throughput units for the Event Grid namespace SKU.')
@minValue(1)
@maxValue(40)
param capacity int = 1

@description('MQTT topic templates matching contracts/ (device_id wildcard).')
param topicTemplates array = [
  'feeder/+/telemetry'
  'feeder/+/status'
  'feeder/+/cmd/tare'
  'feeder/+/cmd/tare/result'
]

// Built-in roles
var eventHubsDataSenderRoleId = '2b629674-e913-4c01-ae53-ef4638d8f975'
var eventGridDataSenderRoleId = 'd5a91429-5739-47e2-a06b-3470a27159e7'

var namespaceName = '${namePrefix}-egns'
var customTopicName = '${namePrefix}-egt-mqtt'
var topicSpaceName = 'feeder-topics'
var subscriptionName = 'mqtt-to-eventhubs'

// Custom Event Grid topic used as MQTT route destination.
// See README.md in this folder for why this is preferred over namespace-topic routing in a single Bicep deploy.
resource mqttRouteTopic 'Microsoft.EventGrid/topics@2025-02-15' = {
  name: customTopicName
  location: location
  tags: tags
  properties: {
    inputSchema: 'CloudEventSchemaV1_0'
    publicNetworkAccess: 'Enabled'
  }
}

resource eventGridNamespace 'Microsoft.EventGrid/namespaces@2024-06-01-preview' = {
  name: namespaceName
  location: location
  tags: tags
  sku: {
    name: 'Standard'
    capacity: capacity
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    isZoneRedundant: false
    publicNetworkAccess: 'Enabled'
    topicSpacesConfiguration: {
      state: 'Enabled'
      routeTopicResourceId: mqttRouteTopic.id
      routingIdentityInfo: {
        type: 'SystemAssigned'
      }
      maximumClientSessionsPerAuthenticationName: 8
      maximumSessionExpiryInHours: 1
    }
  }
}

resource topicSpace 'Microsoft.EventGrid/namespaces/topicSpaces@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: topicSpaceName
  properties: {
    description: 'MQTT topic space for Smart Cat Feeder contract topics (feeder/{device_id}/…).'
    topicTemplates: topicTemplates
  }
}

// Portfolio defaults: all authenticated clients may publish and subscribe on the feeder topic space.
// Tighten with client groups once device and commands identities are provisioned.
resource publisherBinding 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'feeder-publishers'
  properties: {
    description: 'Allow publishers on feeder topic space'
    clientGroupName: '$all'
    permission: 'Publisher'
    topicSpaceName: topicSpace.name
  }
}

resource subscriberBinding 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'feeder-subscribers'
  properties: {
    description: 'Allow subscribers on feeder topic space'
    clientGroupName: '$all'
    permission: 'Subscriber'
    topicSpaceName: topicSpace.name
  }
}

// Namespace MI must be Event Grid Data Sender on the custom route topic.
resource eventGridDataSenderRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(mqttRouteTopic.id, eventGridNamespace.id, eventGridDataSenderRoleId)
  scope: mqttRouteTopic
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', eventGridDataSenderRoleId)
    principalId: eventGridNamespace.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// Push MQTT-routed CloudEvents from the custom topic to Event Hubs.
resource mqttToEventHubs 'Microsoft.EventGrid/eventSubscriptions@2025-02-15' = {
  name: subscriptionName
  scope: mqttRouteTopic
  properties: {
    eventDeliverySchema: 'CloudEventSchemaV1_0'
    destination: {
      endpointType: 'EventHub'
      properties: {
        resourceId: eventHubResourceId
      }
    }
  }
  dependsOn: [
    eventHubsSenderRole
  ]
}

resource eventHubNamespaceScope 'Microsoft.EventHub/namespaces@2024-01-01' existing = {
  name: last(split(eventHubsNamespaceId, '/'))
}

// Event Grid delivery into Event Hubs (Microsoft-managed for classic custom-topic subscriptions).
// Also grant the namespace MI sender rights for future namespace-topic / MI push migrations.
resource eventHubsSenderRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(eventHubsNamespaceId, eventGridNamespace.id, eventHubsDataSenderRoleId)
  scope: eventHubNamespaceScope
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', eventHubsDataSenderRoleId)
    principalId: eventGridNamespace.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

output namespaceId string = eventGridNamespace.id
output namespaceName string = eventGridNamespace.name
output namespacePrincipalId string = eventGridNamespace.identity.principalId
output mqttHostname string = '${eventGridNamespace.name}.eventgrid.azure.net'
output mqttPort int = 8883
output routeTopicId string = mqttRouteTopic.id
output routeTopicName string = mqttRouteTopic.name
output topicSpaceName string = topicSpace.name
output eventSubscriptionName string = mqttToEventHubs.name
