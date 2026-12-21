using Feeder.Domain.Entities;

namespace Feeder.Application.Ingestion;

/// <summary>
/// One telemetry reading plus the time the message entered Event Hubs.
/// </summary>
public sealed record IncomingReading(WeightReading Reading, DateTimeOffset EnqueuedAt);
