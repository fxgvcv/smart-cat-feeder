# Local development

Run the ingestion path on a developer machine:

MQTT client → local Event Grid → Event Hubs emulator → Ingestion Function (`func start`) → SQL Server.

Integration tests still use Testcontainers (ADR 007). This environment is for manual local runs.

## Prerequisites

- Docker Engine and Docker Compose
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local) (`func`)
- EF Core tools: `dotnet tool install --global dotnet-ef`

## 1. Create `local/.env`

SQL Server needs an `sa` password. The password stays in `local/.env`, which is gitignored. The committed example uses a placeholder only:

```bash
cp local/.env.example local/.env
```

Edit `local/.env` and replace `<password>` with a password that meets SQL Server complexity rules (upper case, lower case, digit, and symbol). Do not commit that file.

The repository root `.cursorignore` lists `.env`, `**/.env`, `local.settings.json`, and `**/secrets.h` so Cursor AI tools do not read those local secret files.

## 2. Start the local environment

From the repository root:

```bash
docker compose -f local/docker-compose.yml --env-file local/.env up --build -d
```

This starts Azurite, the Event Hubs emulator (event hub `feeder-telemetry` with 4 partitions and consumer group `ingestion`), SQL Server, and the local Event Grid MQTT broker on port 1883.

Wait until SQL Server is healthy:

```bash
docker compose -f local/docker-compose.yml --env-file local/.env ps
```

## 3. Apply EF migrations

Replace `<password>` with the same value as `MSSQL_SA_PASSWORD` in `local/.env`:

```bash
export FEEDER_SQL_CONNECTION_STRING="Server=127.0.0.1,1433;Database=Feeder;User Id=sa;Password=<password>;TrustServerCertificate=True;Encrypt=True"
dotnet ef database update --project src/Feeder.Infrastructure --startup-project src/Feeder.Infrastructure
```

## 4. Start the Ingestion Function

Copy the example settings and put the same SQL password in `ConnectionStrings:FeederSql`:

```bash
cp src/Feeder.Functions.Ingestion/local.settings.json.example src/Feeder.Functions.Ingestion/local.settings.json
```

Edit `src/Feeder.Functions.Ingestion/local.settings.json` and replace `<password>`. Then:

```bash
cd src/Feeder.Functions.Ingestion
func start
```

The Function reads the Event Hubs emulator through `EventHubConnection` and checkpoints to Azurite through `AzureWebJobsStorage=UseDevelopmentStorage=true`.

In Azure the Function keeps identity-based settings (`EventHubConnection__fullyQualifiedNamespace` and SQL managed identity). Bicep configures those in Slice 6.

## 5. Manual smoke test

Publish one valid telemetry message as client `feeder-01`. Use a current UTC timestamp in milliseconds so the reading is stored. Example with `mosquitto_pub` in a container (from another terminal, repository root):

```bash
TS=$(python3 -c 'import time; print(int(time.time() * 1000))')
docker run --rm --network host eclipse-mosquitto:2.0.21 \
  mosquitto_pub -h 127.0.0.1 -p 1883 -i feeder-01 \
  -t feeder/feeder-01/telemetry \
  -m "{\"ts\":${TS},\"weight_g\":312.4,\"stable\":true,\"seq\":1024}"
```

Confirm one row in `Readings`. Replace `<password>` with the `sa` password:

```bash
docker compose -f local/docker-compose.yml --env-file local/.env exec sql \
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P '<password>' -C -d Feeder \
  -Q "SELECT DeviceId, Timestamp, WeightGrams, IsStable, Sequence, EnqueuedAt, IsClockSuspect FROM Readings;"
```

You should see `feeder-01` with `WeightGrams` `312.4` and `Sequence` `1024`.

## Run a simulated meal

With the compose stack and Ingestion Function already running (steps 2–4), leave `Detection__WindowSeconds` at the default `300` (or omit it). Run a real-time meal (~8 minutes wall clock at `--speed 1`):

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario meal \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 1
```

The simulator uses the **real clock** for every `ts`. When it finishes, query SQL (replace `<password>`):

```bash
docker compose -f local/docker-compose.yml --env-file local/.env exec sql \
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P '<password>' -C -d Feeder \
  -Q "SELECT DeviceId, StartedAt, EndedAt, ConsumedGrams FROM Meals WHERE DeviceId = 'feeder-01' ORDER BY EndedAt; SELECT DeviceId, LastReadingAt FROM DetectorStates WHERE DeviceId = 'feeder-01';"
```

Expect one `Meals` row for `feeder-01` with `ConsumedGrams` ≈ `12`, and `DetectorStates.LastReadingAt` advanced.

## Accelerated meal demo

To finish in seconds, keep real timestamps and scale **detection** only — never invent time, and do **not** scale the 60 s clock-skew window.

1. Stop the Function if it is running.
2. In `src/Feeder.Functions.Ingestion/local.settings.json`, set:

```json
"Detection__WindowSeconds": "5"
```

3. Start the Function again. It should log a warning that Detection thresholds are non-default.
4. Run:

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario meal \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5
```

5. Query `Meals` as above. Expect ≈ `12` g for `feeder-01`.

Restore `Detection__WindowSeconds` to `300` (or remove the override) when you are done.

## Faulty clock demo

With default Detection thresholds (and clock-skew tolerance still 60 s), publish a meal whose `ts` is two minutes ahead:

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario meal \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5 \
  --clock-offset-seconds 120
```

For this demo, either use a fresh database device row or a device id that has no open meal. Query:

```bash
docker compose -f local/docker-compose.yml --env-file local/.env exec sql \
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P '<password>' -C -d Feeder \
  -Q "SELECT DeviceId, Timestamp, IsClockSuspect FROM Readings WHERE DeviceId = 'feeder-01' ORDER BY Timestamp DESC; SELECT DeviceId, StartedAt, ConsumedGrams FROM Meals WHERE DeviceId = 'feeder-01'; SELECT DeviceId, LastReadingAt FROM DetectorStates WHERE DeviceId = 'feeder-01';"
```

Expect `IsClockSuspect = 1` on the new readings, **no** new `Meals` row from those readings, and `DetectorStates.LastReadingAt` **not** advanced by the suspect timestamps.

## Device presence

Accelerated presence demo. Keep real timestamps; shorten only the offline threshold. The real rule is `DevicePresence` in Domain (`OfflineAfterSeconds = 600` by default). For this demo set `Presence__OfflineAfterSeconds=10`.

1. Stop the Function if it is running.
2. In `src/Feeder.Functions.Ingestion/local.settings.json`, set:

```json
"Presence__OfflineAfterSeconds": "10"
```

(or under `"Presence": { "OfflineAfterSeconds": "10" }`). The Function should log a warning that Presence thresholds are non-default.

3. Start the Function again.
4. Run the three cases below. Each uses:

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario idle \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5
```

Query `DeviceStatuses` for `feeder-01` (replace `<password>`). The SQL `CASE` mirrors presence for the demo only — production evaluation is `DevicePresence.Evaluate` in Domain:

```bash
docker compose -f local/docker-compose.yml --env-file local/.env exec sql \
  /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P '<password>' -C -d Feeder \
  -Q "SELECT DeviceId, LastSeenAt, IsLastWill, Firmware, UptimeSeconds,
       CASE
         WHEN IsLastWill = 1 THEN 'Offline/LastWill'
         WHEN DATEDIFF(second, LastSeenAt, SYSUTCDATETIME()) >= 10 THEN 'Offline/Silent'
         ELSE 'Online'
       END AS DemoPresence
     FROM DeviceStatuses WHERE DeviceId = 'feeder-01';"
```

### 1. Online

Run idle (no crash/freeze). While it is running, query. Expect `IsLastWill = 0` and `LastSeenAt` updating about every 5 seconds (status heartbeat).

### 2. Last Will

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario idle \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5 \
  --crash-after-seconds 15
```

After the simulator exits (MQTT dropped without DISCONNECT), query. Expect `IsLastWill = 1` and DemoPresence `Offline/LastWill`.

### 3. Silent

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario idle \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5 \
  --freeze-after-seconds 15
```

Leave the process running after it prints the freeze line (MQTT stay-alive continues; no Last Will). Wait at least 15 more seconds, then query. Expect `IsLastWill = 0` and `LastSeenAt` older than 10 seconds (DemoPresence `Offline/Silent`). Stop the simulator with Ctrl+C when done.

Restore `Presence__OfflineAfterSeconds` to `600` (or remove the override) when you are done.

## MCP `get_device_status`

The MCP server reads presence through Application `GetDevicePresence`. It does not write SQL. Development listens on `http://127.0.0.1:5080` only. There is no authentication.

1. Keep the compose stack and Ingestion Function running (steps 2–4).
2. Put the SQL password in user secrets or the environment. `src/Feeder.Mcp/appsettings.Development.json` has a `<password>` placeholder only:

```bash
export ConnectionStrings__FeederSql="Server=127.0.0.1,1433;Database=Feeder;User Id=sa;Password=<password>;TrustServerCertificate=True;Encrypt=True"
```

3. Start the MCP server:

```bash
dotnet run --project src/Feeder.Mcp
```

4. List tools and call `get_device_status` with MCP Inspector:

```bash
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/list
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/call --tool-name get_device_status
```

Cursor example (local only; do not commit a live `.cursor/mcp.json` if it would hold secrets):

```json
{
  "mcpServers": {
    "smart-cat-feeder": {
      "url": "http://127.0.0.1:5080/mcp"
    }
  }
}
```

### Online

Run the idle simulator, then call `get_device_status`. Expect `presence` `online` for `feeder-01`. Simulator firmware contains `+sim`, so `is_simulator` is `true`.

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario idle \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5
```

### Last Will

Stop the idle simulator if it is still running, then crash:

```bash
dotnet run --project simulator/Feeder.Simulator -- \
  --scenario idle \
  --device feeder-01 \
  --host 127.0.0.1 \
  --port 1883 \
  --speed 60 \
  --heartbeat-seconds 5 \
  --crash-after-seconds 15
```

After the simulator exits, call `get_device_status` again. Expect `presence` `offline` and `reason` `last_will`. Firmware from the last status is kept (`0.1.0+sim` for the simulator), so `is_simulator` stays `true`.

## MCP `get_meals`

`get_meals` reads completed meals through Application `GetMeals`. Local days use `Feeder:TimeZone` (default `America/Sao_Paulo`). There is no authentication.

1. Keep the compose stack, Ingestion Function, and MCP server running as for `get_device_status`.
2. For a fast demo, use the accelerated meal steps above (`Detection__WindowSeconds=5`, simulator `--scenario meal --speed 60`).
3. Call the tool with no arguments (today, default device):

```bash
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/call --tool-name get_meals
```

Expect one meal of about 12 g for today on `feeder-01`.

## Remote tare (local)

The Commands Function only publishes `cmd/tare`. The simulator applies the tare and publishes `cmd/tare/result`. Ingestion stores the result and the following telemetry (`last_tare_ts`, weight near 0 g). There is no authentication.

1. Keep the compose stack and Ingestion Function running (steps 2–4). Apply the EF migration that creates `TareRequests`.
2. Copy `src/Feeder.Functions.Commands/local.settings.example.json` to `local.settings.json` and put the SQL password in `ConnectionStrings:FeederSql`.
3. Start the Commands Function on a second port:

```bash
cd src/Feeder.Functions.Commands
func start --port 7072
```

4. Run the idle simulator (`--scenario idle --device feeder-01 --host 127.0.0.1 --port 1883`) and wait until telemetry is near 300 g.
5. Request a tare:

```bash
curl -sS -D - -X POST http://127.0.0.1:7072/api/devices/feeder-01/tare
```

Expect **202 Accepted** and a JSON body with `request_id`. Then query `TareRequests` (status `Succeeded`), the next `Readings` row (near 0 g), and confirm `Meals` has no new row from the jump.

## MCP `tare_scale`

`tare_scale` is destructive. It checks presence, POSTs the Commands Function, and polls `GetTareRequest` for `Tare:WaitSeconds` (default 15). There is no authentication. Keep the compose stack, Ingestion Function, Commands Function (`func start --port 7072`), idle simulator, and MCP server running.

```bash
npx @modelcontextprotocol/inspector --cli http://127.0.0.1:5080/mcp --method tools/call --tool-name tare_scale
```

Expect `outcome` `succeeded` and a positive `elapsed_seconds`. Then crash the simulator (`--crash-after-seconds 15`) and call again. Expect `outcome` `not_sent` because the device is offline.

More MCP host notes: [`src/Feeder.Mcp/README.md`](../src/Feeder.Mcp/README.md). More simulator flags: [`simulator/README.md`](../simulator/README.md).

## What differs from the cloud

| Local | Cloud |
|---|---|
| MQTTnet broker on port 1883, no TLS, no authentication | Event Grid MQTT on port 8883 with TLS and X.509 |
| Topic space: devices publish only to their own telemetry, status, and `cmd/tare/result`; `feeder-commands` publishes only to `feeder/+/cmd/tare` | Device topic spaces allow only telemetry, status, and `cmd/tare/result` for that client; the commands client publishes only `cmd/tare` |
| CloudEvent `source` is `local-event-grid` | CloudEvent `source` is the Event Grid namespace |
| JSON object payloads go in CloudEvent `data` | MQTT v3 payloads are typically forwarded in `data_base64` |
| Event hub `feeder-telemetry` has 4 partitions | Bicep default partition count is 2 |
| Function uses the emulator connection string and a SQL password | Function uses managed identity; Slice 6 Bicep sets those app settings |

The emulator connection string (`SharedAccessKey=SAS_KEY_VALUE`, `UseDevelopmentEmulator=true`) is Microsoft's fixed, public development value. It is not a secret.

## Stop

```bash
docker compose -f local/docker-compose.yml --env-file local/.env down
```
