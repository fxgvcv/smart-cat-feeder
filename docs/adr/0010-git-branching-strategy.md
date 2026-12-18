# ADR 0010: Git branching — dual-trunk TBD with product integration

## Status

Accepted

## Context

The initial repository structure did not document a Git flow. This is a solo portfolio monorepo with two natural cadences:

- **Cloud** (Azure Functions, MCP, SQL, Bicep, simulator, most of `src/`) will change often during iteration.
- **Firmware** (ESP32 under `firmware/`) will change more slowly, especially before and after hardware arrives.

Trunk Based Development (TBD) fits the project scale better than long-lived Git Flow release trains. A single trunk would force firmware and cloud to always advance in lockstep; two trunks let each area move at its own pace while still sharing one repo. A product integration branch is still needed so a known-compatible combination of cloud, firmware, and MQTT contracts can be tagged and “released” together.

## Decision

Use **Trunk Based Development with two area trunks plus one product integration branch**.

### Long-lived branches

| Branch | Role |
|---|---|
| `trunk/cloud` | Cloud trunk. Default integration line for backend, infra, simulator, and cloud-facing tests. |
| `trunk/firmware` | Firmware trunk. Default integration line for ESP32 work under `firmware/`. |
| `main` | Product integration / release line. Holds a coherent snapshot of cloud + firmware + `contracts/` that we treat as the product baseline. Tags and portfolio demos come from here. |

**Why these names:** `trunk/*` makes the TBD trunks obvious and avoids multiple “main-*” branches competing for meaning. Keeping the product line as `main` matches common GitHub defaults (default branch, PR base for “shipped” work) and signals “what the product is right now,” not “where daily cloud commits land.”

### Short-lived branches

Branch from the trunk that owns the change:

- `feature/<name>` — new work
- `bugfix/<name>` — fixes

Merge back into that trunk with short lifetimes (hours/days, not weeks). Prefer small PRs. Do not open long-lived environment or release branches beyond `main` and the two trunks.

### How work flows

1. Day-to-day cloud work: `feature/*` or `bugfix/*` → `trunk/cloud`.
2. Day-to-day firmware work: `feature/*` or `bugfix/*` → `trunk/firmware`.
3. When cloud and firmware (and contracts) are compatible and worth promoting: merge or integrate both trunks into `main` (explicit PR(s) into `main`), then tag if needed.
4. Shared **`contracts/`**: treat as product surface. Prefer landing contract changes so both trunks can consume them; promote to `main` when the pair is validated. Avoid drifting incompatible contract versions on the two trunks for long.

This ADR does **not** define CI/CD filters or deploy pipelines; those come later under `.github/workflows/`.

## Consequences

- Cloud can iterate quickly on `trunk/cloud` without waiting on firmware.
- Firmware can stay stable on `trunk/firmware` while cloud experiments.
- `main` is the intentional product baseline — not the dumping ground for every WIP commit.
- Contributors must pick the correct trunk before opening a branch; cross-cutting changes (especially contracts) need a short plan to update both sides and then `main`.
- Slightly more mental overhead than single-trunk TBD; acceptable for the cloud-vs-firmware cadence split.
