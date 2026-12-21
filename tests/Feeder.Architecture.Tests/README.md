# Feeder.Architecture.Tests

Fails the build if a Clean Architecture dependency is broken.

## Rules

1. `Feeder.Domain` does not depend on any other solution assembly.
2. `Feeder.Application` depends only on `Feeder.Domain` among solution assemblies.
3. `Feeder.Domain` and `Feeder.Application` do not depend on `Feeder.Infrastructure`.
4. No assembly depends on `Feeder.Functions.Ingestion`, `Feeder.Functions.Commands`, or `Feeder.Mcp`.
5. `Feeder.Domain` and `Feeder.Application` do not use types from `Azure.*`, `Microsoft.Azure.*`, or `Microsoft.EntityFrameworkCore.*`.

## Coverage instrumentation

Coverage collection injects identically named tracker types into every assembly under `Microsoft.CodeCoverage`. Those artifacts are not product dependencies, so the rules ignore types in that namespace. Without the exclusion, ArchUnitNET can treat a tracker type in one assembly as a dependency on the same-named tracker in another assembly and fail a rule that the product code did not break.
