using Feeder.Domain.Services;

namespace Feeder.Application.Abstractions;

/// <summary>
/// Persisted detector snapshot and the last reading timestamp fed to that detector.
/// </summary>
public sealed record DetectorState(
    DetectorSnapshot Snapshot,
    DateTimeOffset? LastReadingAt);
