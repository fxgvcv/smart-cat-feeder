# ADRs — decisões de arquitetura

Lista das decisões já tomadas. Cada item deve virar um ADR formal depois.

## Decisões tomadas

1. **Event Grid MQTT** em vez de IoT Hub
2. **Event Hubs** como buffer entre o Event Grid e a Function de ingestão
3. **Azure SQL** em vez de NoSQL, porque as consultas são agregações
4. **Monorepo**
5. **Duas Function Apps** (ingestão e comandos)
6. **Function de comandos como cliente MQTT** (escolha pelo desafio; alternativa: HTTP Publish do Event Grid, em preview)
7. **MCP no Container Apps com Docker** (escolha para praticar Docker; alternativa: Functions)
8. **Bicep** como IaC
9. **Clean Architecture** no backend .NET (Domain, Application, Infrastructure e entradas)

## Em aberto (não decidir ainda)

- EF Core ou Dapper na persistência
- Biblioteca MQTT do .NET
