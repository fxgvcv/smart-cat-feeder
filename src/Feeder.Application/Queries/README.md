# Queries/

Queries used by MCP tools:

- `GetDevicePresence` — Online/Offline/Unknown at query time via `DevicePresence.Evaluate` and `TimeProvider`
- `GetMeals` — meals grouped by local day. A meal belongs to the local day of `StartedAt`. UTC bounds come from `TimeZoneInfo` for `Feeder:TimeZone` (default `America/Sao_Paulo`). Inclusive range of at most 31 days; days with no meals are included as zeros. `TimeProvider` is used only to know today in that time zone.
- `GetTareRequest` — load one tare request by id. The MCP `tare_scale` tool polls this until Succeeded, Failed, or `Tare:WaitSeconds` (default 15).
- Planned: `GetBowlWeight`, `GetDailySummary`, `EstimateFoodForTrip`, `PredictRefill`, `GetDeviceStats`, `GetCalibrationInfo`, `GetTareResult`

Read-only via repositories.
