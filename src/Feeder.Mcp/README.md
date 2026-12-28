# Feeder.Mcp

MCP server in C#, packaged with Docker and hosted on Azure Container Apps.

## Responsibility

- Expose tools for Claude (usage) and Cursor (development/stats)
- **Read only** from SQL via Application queries
- Tare the scale via HTTP to the Commands Function; poll `GetTareResult` for up to 10 s (not in this slice)

This slice hosts Streamable HTTP (`ModelContextProtocol.AspNetCore`) and the read-only tools `get_device_status` and `get_meals`. There is no authentication. In Development the process listens on `http://127.0.0.1:5080` only. `appsettings.Development.json` sets `AllowedHosts` to `localhost;127.0.0.1` so a foreign `Host` header is rejected (DNS rebinding). The production host list is decided with authentication in Slice 6.

`Feeder:TimeZone` is a single IANA id (default `America/Sao_Paulo`). It is resolved at startup with `TimeZoneInfo.FindSystemTimeZoneById`. An invalid id fails startup with a clear message. Local meal days use that zone; bounds are converted to UTC with `TimeZoneInfo`, never a fixed offset.

## Run locally

Start the local compose stack, apply migrations, and run the Ingestion Function as in [`docs/local-development.md`](../../docs/local-development.md). Then set the SQL password without committing it.

`appsettings.Development.json` uses a `<password>` placeholder. Override it with user secrets or the environment:

```bash
cd src/Feeder.Mcp
dotnet user-secrets set "ConnectionStrings:FeederSql" "Server=127.0.0.1,1433;Database=Feeder;User Id=sa;Password=<password>;TrustServerCertificate=True;Encrypt=True"
```

Or:

```bash
export ConnectionStrings__FeederSql="Server=127.0.0.1,1433;Database=Feeder;User Id=sa;Password=<password>;TrustServerCertificate=True;Encrypt=True"
```

Start the server from the repository root:

```bash
dotnet run --project src/Feeder.Mcp
```

The MCP endpoint is `http://127.0.0.1:5080/mcp`.

Optional settings:

| Key | Default | Meaning |
|---|---|---|
| `Mcp:DefaultDeviceId` | `feeder-01` | Device used when a tool omits `device_id` |
| `Feeder:TimeZone` | `America/Sao_Paulo` | IANA time zone for local meal days |
| `Presence:OfflineAfterSeconds` | `600` | Same presence rule as Domain; a non-default value logs a startup warning |

## MCP Inspector

With the server running:

```bash
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/list
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/call --tool-name get_device_status
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/call --tool-name get_meals
```

The Inspector UI (`npx @modelcontextprotocol/inspector`) can also connect to Streamable HTTP at `http://127.0.0.1:5080/mcp`.

## Cursor

Example only. Copy into a local `.cursor/mcp.json` if you want Cursor to use this server. Do not commit secrets.

```json
{
  "mcpServers": {
    "smart-cat-feeder": {
      "url": "http://127.0.0.1:5080/mcp"
    }
  }
}
```

## `get_device_status`

Read-only. Calls Application `GetDevicePresence`. Optional `device_id` (`feeder-NN`) defaults to `Mcp:DefaultDeviceId`. An unknown device is not an error: `presence` is `unknown`.

Structured fields: `device_id`, `presence` (`online` / `offline` / `unknown`), `reason` (`last_will` / `silent` / `never_seen` / `null`), `last_seen_at` (UTC ISO 8601), `seconds_since_last_seen`, `firmware`, `is_simulator` (`true` when firmware contains `+sim`), `rssi_dbm`, `uptime_seconds`, `offline_after_seconds` (from `Presence:OfflineAfterSeconds`, default 600).

Offline silence means no status message within that configured window. A Last Will keeps the last known firmware and other informative fields when a prior status exists, so `is_simulator` can stay true after a simulator crash.

## `get_meals`

Read-only. Calls Application `GetMeals`. Optional `device_id` (`feeder-NN`) defaults to `Mcp:DefaultDeviceId`. Optional `date` is `YYYY-MM-DD`, `today`, or `yesterday` (default today in `Feeder:TimeZone`). Optional `to_date` is an inclusive `YYYY-MM-DD` end (default = `date`). Invalid values are a tool error. The inclusive range may span at most 31 days.

A local day is 00:00–24:00 in the configured zone. A meal belongs to the local day in which it started. Days with no meals appear with zero count and zero grams.

Structured fields: `device_id`, `time_zone`, `today_local`, `from_date`, `to_date`, `total_grams`, `meal_count`, `days` (`date`, `meal_count`, `total_grams`), `meals` (`started_at_local`, `ended_at_local`, `started_at_utc`, `consumed_grams`).
