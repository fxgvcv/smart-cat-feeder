# Feeder.Mcp

MCP server in C#, packaged with Docker and hosted on Azure Container Apps.

## Responsibility

- Expose tools for Claude (usage) and Cursor (development/stats)
- **Read only** from SQL via Application queries
- Tare the scale via HTTP to the Commands Function; poll `GetTareResult` for up to 10 s

No `.csproj` yet.
