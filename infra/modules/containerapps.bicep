@description('Azure region for Container Apps.')
param location string

@description('Resource name prefix (short, lowercase).')
param namePrefix string

@description('Common tags applied to all resources.')
param tags object = {}

@description('Log Analytics workspace resource ID (for environment diagnostic settings).')
param logAnalyticsWorkspaceId string

@description('Application Insights connection string for the MCP container.')
param appInsightsConnectionString string

@description('Container image for the MCP server. Placeholder until Feeder.Mcp is published.')
param mcpImage string = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

@description('CPU cores for the MCP revision as a JSON number string (for example 0.25).')
param cpu string = '0.25'

@description('Memory for the MCP revision.')
param memory string = '0.5Gi'

@description('Minimum replicas (0 allows scale-to-zero).')
param minReplicas int = 0

@description('Maximum replicas.')
param maxReplicas int = 2

@description('Extra environment variables (name/value objects, non-secret).')
param extraEnv array = []

var environmentName = '${namePrefix}-cae'
var appName = '${namePrefix}-mcp'

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: environmentName
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'azure-monitor'
    }
  }
}

// Azure Monitor destination requires a diagnostic setting to route logs.
// Official categories: ContainerAppConsoleLogs, ContainerAppSystemLogs.
// https://learn.microsoft.com/azure/container-apps/log-options
// https://learn.microsoft.com/azure/azure-monitor/reference/supported-logs/microsoft-app-managedenvironments-logs
resource containerAppsDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'send-to-law'
  scope: containerAppsEnvironment
  properties: {
    workspaceId: logAnalyticsWorkspaceId
    logs: [
      {
        category: 'ContainerAppConsoleLogs'
        enabled: true
      }
      {
        category: 'ContainerAppSystemLogs'
        enabled: true
      }
    ]
  }
}

resource mcpApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: appName
  location: location
  tags: union(tags, {
    role: 'mcp'
  })
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'Http'
        allowInsecure: false
      }
    }
    template: {
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
      }
      containers: [
        {
          name: 'mcp'
          image: mcpImage
          resources: {
            cpu: json(cpu)
            memory: memory
          }
          env: concat([
            {
              name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
              value: appInsightsConnectionString
            }
            {
              name: 'ASPNETCORE_URLS'
              value: 'http://+:8080'
            }
          ], extraEnv)
        }
      ]
    }
  }
}

output environmentId string = containerAppsEnvironment.id
output environmentName string = containerAppsEnvironment.name
output containerAppId string = mcpApp.id
output containerAppName string = mcpApp.name
output principalId string = mcpApp.identity.principalId
output fqdn string = mcpApp.properties.configuration.ingress.fqdn
