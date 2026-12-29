# Architecture dependency audit v1

**Integrated baseline:** main, 29 December 2026.  
**Scope:** project references and concrete source-level dependencies on the combat/runtime path.  
**Status:** initial dependency violations corrected; the remaining inward/outward references are intentional and documented. The integration chain is now merged.

## 1. Project dependency graph

```text
MythicalExodus.Domain
        ↑
MythicalExodus.Application
        ↑                 ↑
MythicalExodus.Infrastructure
        ↑
MythicalExodus.Headless

Tests and benchmarks are outer consumers and may reference the projects they exercise.
```

More precisely:

| Project | Direct project references | Assessment |
|---|---|---|
| Domain | None | Correct leaf layer. |
| Application | Domain | Correct inward dependency. |
| Infrastructure | Domain, Application | Intentional adapter dependency: implements Application-owned repository, persistence and catalog contracts. |
| Headless | Application, Infrastructure | Intentional composition root; constructs concrete adapters and wires application services. |
| Domain.Tests | Domain, Application, Infrastructure, Headless | Test host, not a production dependency. The project name is historical and broader than its current scope. |
| Performance | Domain, Application, Infrastructure | Explicit benchmark host. |

There are no project-reference cycles in the current graph. All projects target `net8.0`; shared compiler settings are centralized in `Directory.Build.props`.

## 2. Source-level findings

### Correct dependencies retained

- Domain models and rules do not reference Application, Infrastructure, Headless, Unity or Unreal.
- Application orchestration depends on Domain models and contracts.
- Infrastructure implementations depend inward on Application-owned ports and Domain models. This is the expected direction for adapters; moving those interfaces into Infrastructure would invert the dependency.
- Headless is the composition root. It is allowed to reference both Application abstractions and Infrastructure implementations.
- Calculation coordination and combat impact resolution remain separate responsibilities. The calculation coordinator distributes calculation contracts; the impact-resolution coordinator orchestrates the combat impact use case.

### Corrected dependency

`CombatWeaponPoseTrack`, `CombatWeaponPoseKeyframe` and the immutable weapon-local `CombatWeaponPose` were authored combat-domain data, but were declared in `MythicalExodus.Application.Combat`. The Infrastructure JSON catalog consequently had to reference Application merely to construct a weapon pose track.

These immutable data types now live in `MythicalExodus.Domain.Combat`. The operation that transforms a local pose using `CombatantSpatialState` remains an Application extension, because the authoritative spatial snapshot is an application runtime concern. The JSON catalog now maps authored data directly to Domain models, and Application request types consume those models. This removes the unnecessary Infrastructure-to-Application model dependency without moving runtime orchestration into Domain.

### Corrected Application submodule dependency

`ICombatTemporalStateStore` previously imported `Application.Calculations` only to inherit `ICombatantCombatStateSink`, while the calculation consumers imported the temporal store from `Application.Combat`. That created an avoidable two-way conceptual dependency between the Combat and Calculations areas.

`ICombatantCombatStateSink` now belongs to `Application.Combat`, alongside the temporal state owner contract. The Calculations consumers depend on that port, while the Combat temporal store no longer imports the Calculations namespace. The calculation coordinator remains a consumer-dispatch mechanism and does not become the owner of combat persistence contracts.

### Corrected Combat ↔ Persistence dependency

`IGameSaveTransactionStore` previously lived in `Application.Persistence` but imported `Application.Combat` solely for `CombatTemporalState`. At the same time, `CombatantRegistrationService` in `Application.Combat` consumed that persistence port, creating an avoidable two-way dependency between those application areas.

`CombatTemporalState` is an immutable, revisioned combat-domain state composed entirely of Domain types and now lives in `Domain.Combat`. Its temporal transition operation is public because the application temporal coordinator applies that domain transition. The persistence port now references `Domain.Combat`, not `Application.Combat`. The dependency direction is therefore one-way: Combat application orchestration may consume the persistence port, while the persistence contract no longer depends on the Combat application module.

### Corrected adapter placement

`InMemoryCombatTemporalStateStore` was a concrete reference adapter embedded beside the Application-owned `ICombatTemporalStateStore` port. It has been moved to `Infrastructure.Persistence`; Application now contains only the temporal-store contract, while tests, benchmark hosts and runtime hosts consume the in-memory adapter through the same port as the durable stores. This keeps concrete storage implementations out of the Application layer.

### Intentional Application ports used by Infrastructure

Infrastructure still references Application for:
- `ICombatTemporalStateStore` and its combat-state contracts.
- `ICombatRuntimeCheckpointStore`.
- Player-character, wallet, energy and Nemesis repository contracts.
- Content catalog contracts and application-level combatant profile construction.

These are port/adapter relationships, not a dependency cycle. They should remain until a future generic-framework extraction demonstrates that a separate shared contracts assembly is justified. Do not create a new abstractions project solely to relocate a handful of interfaces.

## 2.2 Application module dependency map

The inspected namespace-level imports form this one-way graph:

```text
Application.Resources ───────→ Application.Architecture
Application.Combat ──────────→ Application.Resources
                      ├──────→ Application.Statistics
                      ├──────→ Application.Persistence
                      ├──────→ Application.Architecture
                      └──────→ Application.Time
Application.Content ─────────→ Application.Combat
Application.Calculations ────→ Application.Combat
```

`Application.Persistence` now depends only on Domain contracts/types; it no longer imports Application.Combat. `Application.Combat` no longer imports Application.Calculations. The resulting application-module graph is acyclic. `Application.Characters`, `Application.Economy`, `Application.Statistics`, `Application.Time` and `Application.Architecture` do not introduce reverse edges into Combat, Content or Calculations in the inspected source set.

## 3. Combat action dependency boundary

The combat path is intended to follow:

```text
Actor input / AI intent
        ↓
Actor-specific admission policy
        ↓
CombatActionInputRouter (validated request bridge)
        ↓
CombatEncounterActionScheduler (shared clock + active executions)
        ↓
CombatActionExecution / Domain timeline
        ↓
Combat impact and simulation coordinators
```

The scheduler now owns only the shared logical clock, combatant registration/activity, and active action executions. `AdvanceTo` never retries deferred requests. `TryScheduleImmediately` admits new requests immediately; `TryStartRetainedAction` starts an intent explicitly retained by an external actor policy. The old `PendingActions` member remains only as a nullable read-compatibility property in the scheduler-state DTO; new captures omit it.

Actor-specific state is outside the scheduler:
- `PlayerCombatActionAdmissionPolicy` implements COMBAT-010 with one pending attack and one latest non-offensive command per player combatant.
- `LegacyQueuedCombatActionCompatibilityPolicy` preserves FIFO requests found in pre-v2 runtime checkpoints only. It is not used for new commands or as a default NPC/enemy policy.
- Both policy snapshots are persisted in the same runtime checkpoint as active scheduler executions. Scheduler notifications can be batched so a policy transition and its corresponding active-action transition are checkpointed together.

The headless host migrates unversioned/version-1 checkpoints by extracting `Scheduler.PendingActions`, validating action IDs and actor references, and restoring them into the explicit legacy compatibility policy. New checkpoints use runtime-checkpoint schema 2, store policy snapshots at the checkpoint root, and omit the legacy scheduler pending field. A direct scheduler restore rejects legacy pending state until the host has migrated it. No saved action is silently dropped.

## 4. Rules for future changes

1. Domain may not reference Application, Infrastructure or Headless.
2. Application may reference Domain, never Infrastructure or Headless.
3. Infrastructure may reference Application ports and Domain, never Headless.
4. Headless is the composition root and may reference Application and Infrastructure.
5. Tests and benchmarks may reference outer layers; production projects must not reference test projects.
6. Keep `CalculationCoordinator` distinct from action admission/scheduling and impact-resolution coordination.
7. Do not introduce a generic Contracts/Abstractions assembly until multiple consumers or a real cycle demonstrate the need.
8. A dependency refactor must include tests and a successful CI build before being called validated.

## 5. Validation status

- Project-reference graph inspected from all production/test/benchmark project files.
- Source ownership of the weapon pose-track model corrected.
- Dependency-only refactor passed a full .NET 8 Release build and test suite in CI run #875.
- Final scheduler/admission/persistence implementation passed restore, full .NET 8 Release build, full test suite and all 12 performance benchmarks in CI run #1023.
- Performance report artifact: https://github.com/RobertDeva/Game-Logic-motor/actions/runs/49538773624/artifacts/16879366540.
