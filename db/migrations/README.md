# db/migrations/

Migrações SQL do Azure SQL (serverless).

## Responsabilidade

Criar e evoluir tabelas e índices usados pela ingestão e pelas consultas do MCP.

## O que entra aqui

- Scripts de schema (leituras, refeições, reabastecimentos, dispositivos, pedidos de tara, etc.)
- Índices alinhados às consultas da Aplicação

Nada implementado ainda. Escolha de EF Core vs Dapper ainda em aberto (ver `docs/adr/`).
