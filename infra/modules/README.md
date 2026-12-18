# infra/modules/

Módulos Bicep por recurso Azure.

## Módulos previstos

- `eventgrid` — broker MQTT
- `eventhubs` — buffer entre Event Grid e a Function de ingestão
- `function-app` — usado duas vezes (ingestão e comandos)
- `sql` — Azure SQL serverless
- `containerapps` — servidor MCP (Docker)
- `monitoring` — Application Insights

Arquivos `.bicep` ainda não criados.
