@description('Azure region for Event Grid MQTT resources. Must match Event Hubs when using push delivery.')
param location string

@description('Resource name prefix (short, lowercase).')
param namePrefix string

@description('Common tags applied to all resources.')
param tags object = {}

@description('Resource ID of the Event Hub that receives routed MQTT messages (CloudEvents).')
param eventHubResourceId string

@description('Throughput units for the Event Grid namespace SKU.')
@minValue(1)
@maxValue(40)
param capacity int = 1

// Event Grid Data Sender — namespace MI publishes routed MQTT CloudEvents to the custom topic.
var eventGridDataSenderRoleId = 'd5a91429-5739-47e2-a06b-3470a27159e7'

var namespaceName = '${namePrefix}-egns'
var customTopicName = '${namePrefix}-egt-mqtt'
var subscriptionName = 'mqtt-to-eventhubs'

// Custom Event Grid topic used as MQTT route destination.
// See eventgrid.README.md for why this is preferred over namespace-topic routing in a single Bicep deploy.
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

// Device uplink: ${client.authenticationName} must equal device_id (contract: feeder-NN).
resource deviceUplinkSpace 'Microsoft.EventGrid/namespaces/topicSpaces@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'device-uplink'
  properties: {
    description: 'Device publish topics scoped to the client authentication name.'
    topicTemplates: [
      'feeder/${'$'}{client.authenticationName}/telemetry'
      'feeder/${'$'}{client.authenticationName}/status'
      'feeder/${'$'}{client.authenticationName}/cmd/tare/result'
    ]
  }
}

// Device downlink: each device may subscribe only under its own cmd/# tree.
resource deviceDownlinkSpace 'Microsoft.EventGrid/namespaces/topicSpaces@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'device-downlink'
  properties: {
    description: 'Device subscribe filter scoped to the client authentication name.'
    topicTemplates: [
      'feeder/${'$'}{client.authenticationName}/cmd/#'
    ]
  }
}

// Commands Function publishes tare to any device; it must not use a device authentication name.
resource commandsPublishSpace 'Microsoft.EventGrid/namespaces/topicSpaces@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'commands-publish'
  properties: {
    description: 'Commands Function publish target for tare commands.'
    topicTemplates: [
      'feeder/+/cmd/tare'
    ]
  }
}

resource commandsSubscribeSpace 'Microsoft.EventGrid/namespaces/topicSpaces@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'commands-subscribe'
  properties: {
    description: 'Commands Function subscribe target for tare results (10 s timeout in the contract).'
    topicTemplates: [
      'feeder/+/cmd/tare/result'
    ]
  }
}

// Groups stay empty until MQTT clients are registered with matching attributes.role.
resource devicesGroup 'Microsoft.EventGrid/namespaces/clientGroups@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'devices'
  properties: {
    description: 'Feeder devices. Register each client with attributes.role = device and authenticationName = device_id.'
    query: 'attributes.role = "device"'
  }
}

resource commandsGroup 'Microsoft.EventGrid/namespaces/clientGroups@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'commands'
  properties: {
    description: 'Commands Function MQTT client. Register with attributes.role = commands.'
    query: 'attributes.role = "commands"'
  }
}

resource devicesPublish 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'devices-publish-uplink'
  properties: {
    description: 'Devices publish only to their own telemetry, status, and tare result topics.'
    clientGroupName: devicesGroup.name
    permission: 'Publisher'
    topicSpaceName: deviceUplinkSpace.name
  }
}

resource devicesSubscribe 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'devices-subscribe-cmd'
  properties: {
    description: 'Devices subscribe only to their own cmd/# tree.'
    clientGroupName: devicesGroup.name
    permission: 'Subscriber'
    topicSpaceName: deviceDownlinkSpace.name
  }
}

resource commandsPublish 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'commands-publish-tare'
  properties: {
    description: 'Commands Function publishes feeder/{device_id}/cmd/tare.'
    clientGroupName: commandsGroup.name
    permission: 'Publisher'
    topicSpaceName: commandsPublishSpace.name
  }
}

resource commandsSubscribe 'Microsoft.EventGrid/namespaces/permissionBindings@2024-06-01-preview' = {
  parent: eventGridNamespace
  name: 'commands-subscribe-result'
  properties: {
    description: 'Commands Function subscribes to feeder/{device_id}/cmd/tare/result.'
    clientGroupName: commandsGroup.name
    permission: 'Subscriber'
    topicSpaceName: commandsSubscribeSpace.name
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
// Delivery uses the Event Grid first-party service, not the namespace MI.
// Do not grant Azure Event Hubs Data Sender to the namespace MI on this path;
// that grant belongs with a later namespace-topic migration.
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
}

output namespaceId string = eventGridNamespace.id
output namespaceName string = eventGridNamespace.name
output namespacePrincipalId string = eventGridNamespace.identity.principalId
output mqttHostname string = '${eventGridNamespace.name}.eventgrid.azure.net'
output mqttPort int = 8883
output routeTopicId string = mqttRouteTopic.id
output routeTopicName string = mqttRouteTopic.name
output eventSubscriptionName string = mqttToEventHubs.name
