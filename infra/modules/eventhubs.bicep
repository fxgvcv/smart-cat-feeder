@description('Azure region for Event Hubs.')
param location string

@description('Resource name prefix (short, lowercase).')
param namePrefix string

@description('Common tags applied to all resources.')
param tags object = {}

@description('Event Hubs namespace SKU name.')
@allowed([
  'Basic'
  'Standard'
])
param skuName string = 'Basic'

@description('Event hub name that receives MQTT-routed CloudEvents (telemetry/status).')
param hubName string = 'feeder-telemetry'

@description('Number of partitions for the event hub.')
@minValue(1)
@maxValue(32)
param partitionCount int = 2

@description('Message retention in days (Basic SKU max is 1).')
@minValue(1)
@maxValue(7)
param messageRetentionInDays int = 1

@description('Consumer group for the ingestion Function.')
param ingestionConsumerGroupName string = 'ingestion'

var namespaceName = '${namePrefix}-evhns'

resource eventHubNamespace 'Microsoft.EventHub/namespaces@2024-01-01' = {
  name: namespaceName
  location: location
  tags: tags
  sku: {
    name: skuName
    tier: skuName
    capacity: skuName == 'Basic' ? 1 : 1
  }
  properties: {
    minimumTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    disableLocalAuth: true
  }
}

resource eventHub 'Microsoft.EventHub/namespaces/eventhubs@2024-01-01' = {
  parent: eventHubNamespace
  name: hubName
  properties: {
    partitionCount: partitionCount
    messageRetentionInDays: messageRetentionInDays
  }
}

resource ingestionConsumerGroup 'Microsoft.EventHub/namespaces/eventhubs/consumergroups@2024-01-01' = {
  parent: eventHub
  name: ingestionConsumerGroupName
}

output namespaceId string = eventHubNamespace.id
output namespaceName string = eventHubNamespace.name
output eventHubId string = eventHub.id
output eventHubName string = eventHub.name
output ingestionConsumerGroupName string = ingestionConsumerGroup.name
output fullyQualifiedNamespace string = '${eventHubNamespace.name}.servicebus.windows.net'
