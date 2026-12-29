# Entities/

- `WeightReading` — telemetry reading: `DeviceId`, UTC `Timestamp`, `WeightGrams`, `IsStable`, `Sequence`, optional `LastTareAt`
- `TareRequest` — remote tare: `RequestId` (≤ 36 chars), `DeviceId`, `RequestedAt`, `Status` (`Pending`, `Succeeded`, `Failed`), `CompletedAt`, `ErrorCode`. Completing a request that is not `Pending` does nothing.
