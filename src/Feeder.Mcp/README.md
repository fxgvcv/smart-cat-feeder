# Feeder.Mcp

Servidor MCP em C#, empacotado em Docker e hospedado em Azure Container Apps.

## Responsabilidade

- Expor tools para Claude (uso) e Cursor (desenvolvimento/estatísticas)
- **Só ler** do SQL via consultas da Aplicação
- Zerar a balança via HTTP na Function de comandos; consultar `GetTareResult` por até 10 s

Sem projeto `.csproj` ainda.
