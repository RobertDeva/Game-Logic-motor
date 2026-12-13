# Complete implemented-mechanics validation matrix

**Baseline commit:** `0035ad4645cf995c2922a00eb0faf8019399c268`  
**Purpose:** define the complete validation surface for the mechanics that exist in code today. This document distinguishes isolated tests, runtime integration evidence, stress coverage, and designed-but-not-implemented mechanics.

## Validation rules

1. A mechanic is counted as implemented only when production code exists; a design document alone is not implementation evidence.
2. A passing unit test proves its tested contract, not that the mechanic works in a complete encounter.
3. Runtime integration tests must exercise the real orchestration path and assert resulting authoritative state.
4. Stress tests must assert correctness and bounded lifecycle behavior, not merely complete without throwing.
5. Presentation animation playback is outside this headless runtime. Authored motion tracks and logical weapon poses can be validated; visual playback cannot.
6. Do not silently add gameplay rules to make a test pass. If a mechanic has no authoritative contract, record it as a gap.

## Implemented mechanics and current test coverage

| Area | Production implementation | Existing focused tests | Integration evidence / status |
|---|---|---|---|
| Character identity, classes and base attributes | `PlayerCharacter`, class defaults, attributes | `PlayerCharacterTests`, `CharacterAttributesTests` | Player instances participate in shared headless runtime tests. |
| Actions, timelines and conditions | Action definitions, timelines, validation, conditions | `ActionDefinitionTests`, `CombatActionTimelineTests`, `CombatActionValidatorTests`, `ConditionSetTests` | Scheduler and runtime tests cover scheduled execution and invalid windows. |
| Input interpretation and defensive intent | Input router and block-input interpreter | `CombatActionInputRouterTests`, `CombatBlockInputInterpreterTests` | Block intent is passed explicitly into scheduled weapon-impact resolution. |
| Scheduler, commitment, queues and cancellation | Encounter action scheduler | `CombatEncounterActionSchedulerTests`, `CombatActionConcurrencyOrderTests` | Two-player integration validates committed block and queued counterattack. |
| Offensive damage | Offensive damage calculator and impact resolution | `OffensiveDamageCalculatorTests`, `CombatCalculationModuleTests` | Runtime impact tests validate damage application. |
| Defensive mitigation | Defensive damage calculator | `DefensiveDamageCalculatorTests` | Runtime impact tests cover the integrated resolution path. |
| Vitality, posture, pressure and recovery | Resource state, posture pressure/recovery, vitality tracks | `CombatantResourceStateTests`, `PosturePressureAndRecoveryTests`, `DerivedPostureRecoveryCalculatorTests`, `VitalityTrackTests` | Two-player runtime test validates posture pressure and no vitality loss on held block. |
| Vitality/posture resonance | Impact resonance and conversion | `ImpactResonanceCalculatorTests`, `CombatResourceImpactApplierTests` | Cross-system coverage should assert both tracks after multiple impact classes. |
| Weapon/body geometry | Body maps, collision geometry and contact detector | `CombatBodyCollisionMapTests`, `CombatGeometryContactDetectorTests`, `CombatGeometryQueryTests`, `CombatContactKinematicsTests`, `CombatContactPointVelocityTests`, `CombatContactRearmTrackerTests` | `HeadlessSpatialRuntimeTests` routes real weapon contact into an impact. |
| Weapon movement and pose tracks | Weapon movement profiles, pose tracks, adaptive sweep sampling | `CombatWeaponMovementProfileTests`, `CombatWeaponPoseTrackTests`, `AdaptiveWeaponSweepSamplingTests` | Authored longsword motion asset is validated; visual animation playback is not part of this headless runtime. |
| Weapon-to-weapon contact and clash | Weapon collision profiles, contact detector, clash resolver | `CombatWeaponCollisionProfileTests`, `CombatWeaponToWeaponContactDetectorTests`, `CombatWeaponClashResolverTests` | `HeadlessSpatialRuntimeTests` exercises clash resolution using two active pose tracks. |
| Weapon execution quality | Cut/execution quality validator | `CombatWeaponExecutionQualityValidatorTests` | Current runtime path coverage should be checked for quality effects on actual impact results. |
| Impact batching, publication and consumers | Resolution coordinator, outbox and dispatcher | `CombatImpactResolutionCoordinatorTests`, `CombatImpactOutboxDispatcherTests` | Verify atomic multi-participant updates and consumer completion in a single scenario. |
| Temporal processing and spatial simulation | Temporal coordinator, spatial simulation and simulation step | `CombatTemporalCoordinatorTests`, `CombatSpatialSimulationTests`, `CombatSimulationStepCoordinatorTests` | Spatial stress tests cover 100/1,000/5,000 combatants; benchmarks cover up to 10,000. |
| Boss phase state | Boss phase state | `BossPhaseStateTests` | Unit coverage exists; complete multi-phase boss encounter orchestration remains a separate integration target. |
| Muertebendita execution | Execution resolver | `MuertebenditaExecutionResolverTests` | Coordinator tests exist for Nemesis final execution; full encounter chain needs integration coverage. |
| Player defeat and resurrection | Defeat coordinator and resurrection state | `PlayerDefeatCoordinatorTests`, `PlayerResurrectionStateTests`, `ResurrectionStateTests` | Verify defeat → available resurrection → restored combat state across persistence boundaries. |
| Nemesis progression and world presence | Progression, world population/presence and final execution coordinators | `NemesisProgressionTests`, `NemesisWorldPopulationCoordinatorTests`, `NemesisWorldPresenceRegistryTests`, `NemesisFinalExecutionCoordinatorTests` | Repository tests cover JSON persistence; end-to-end combat-to-world-memory sequence is a gap to validate. |
| Energy pools and player energy service | Energy state, resource pools and service | `PlayerEnergyStateTests`, `ResourcePoolTests`, `PlayerEnergyStateServiceTests` | Validate spending/restoration through the owning runtime/service path. |
| Derived statistics and modifiers | Calculator, dependency graph and projection cache | `DerivedStatisticsCalculatorTests`, `DerivedStatisticsDependencyGraphTests`, `DerivedStatisticsProjectionCacheTests`, `StatModifierSetTests`, `StatModelTests` | Integration should verify a changed authoritative attribute/modifier reaches combat consumers. |
| Progression cost | Progression cost calculator | `ProgressionCostCalculatorTests` | No claim of a complete player-level-up loop unless separately exercised. |
| Soul wallet and economy persistence | Soul wallet and repository | `SoulWalletTests`, `JsonSoulWalletRepositoryTests` | Validate rewards/transactions together with save-slot persistence where applicable. |
| Combatant content catalogs | JSON profile, weapon-art and weapon-motion catalogs | `JsonCombatantProfileCatalogTests`, `JsonWeaponArtCatalogTests`, `JsonWeaponMotionCatalogTests`, `LongswordMotionAssetTests` | Static content validation; not a complete skill-tree runtime. |
| Character and temporal persistence | JSON legacy repositories and SQLite save stores | `JsonPlayerCharacterRepositoryTests`, `JsonCombatTemporalStateStoreTests`, `SqliteCombatTemporalStateStoreTests` | Runtime restart/resume test exists; multi-slot and migration contracts are covered by persistence tests. |
| Data ownership and architecture boundaries | Ownership registry/guard and project boundaries | `DataOwnershipRegistryTests`, `CombatantRegistrationOwnershipTests`, `ArchitectureBoundaryTests` | Must remain green for every integration path. |

## Explicit exclusions: designed or authored, but not established as implemented gameplay mechanics

The following must not be reported as passed gameplay features merely because a design document or data asset exists:

- Full visual animation playback, rendering, rigging and animation blending.
- Full player progression/level-up loop and all eight-stat growth/reassignment behavior unless an implementation test is added.
- Full weapon-art skill-tree progression and all authored combat arts as executable runtime behavior.
- Poison, bleed and freeze application/accumulation runtime unless production code and tests are added.
- COMBAT-008 fall damage/permanent-death integration: documented, but prior audit identified it as not implemented.
- Full boss encounter orchestration across all authored phases, bars, transition windows and Muertebendita.
- Complete world simulation, reputation graph, event bus, territorial memory, quests and NPC dialogue reactions.
- Complete Nemesis life cycle from defeat through promotion, return encounter and final execution, beyond the implemented coordinators.
- Full campaign/world streaming, navigation, NPC decision-making and presentation systems.

## Required integrated validation campaign

The following are the cross-system scenarios that should be added in dedicated test fixtures. Each scenario must use production coordinators/runtime, not hand-apply expected outcomes.

1. **Offense/defense exchange:** attack timeline → geometric contact → held block → perfect-block/deflect contract where implemented → posture pressure → release → queued response → counter-impact.
2. **Weapon interaction:** simultaneous pose tracks → weapon clash → severity/outcome → verify no unsupported damage, impulse, bind or cancellation side effects.
3. **Impact transaction:** multi-component damage → mitigation → vitality/posture consequences → outbox publication → consumers → verify no duplicate application.
4. **Long encounter:** repeated scheduled actions and contacts → posture recovery → defeat condition → Muertebendita eligibility/execution where valid → defeat/resurrection path.
5. **Boss state:** advance all implemented boss phase transitions with legal and illegal ordering; assert bar/phase state and transition invariants. Do not invent absent encounter orchestration.
6. **Nemesis chain:** defeat memory/progression → world presence update → final execution coordinator; assert persisted state and restart behavior.
7. **Energy/statistics:** attribute/modifier changes → derived-stat projection → energy state/service → combat calculation consumers; assert invalidation and authoritative ownership.
8. **Progression/economy:** progression cost and wallet transaction boundaries; verify no duplicate reward or partial save.
9. **Persistence recovery:** save multiple combatants and temporal state → close/reopen runtime → continue ticks/actions → compare against uninterrupted deterministic run.
10. **Lifecycle/memory:** execute and complete many impacts, clashes and actions; verify transient requests, pose samples, contacts, outbox entries and snapshots are no longer retained after their consumers finish. Preserve only authoritative state and explicitly configured diagnostics.

## Stress dimensions

Run each applicable integrated scenario at increasing deterministic loads:

- Combatants: 2, 10, 100, 1,000, 5,000 and 10,000 where the subsystem supports population scaling.
- Tick duration: short exchange, 10,000 ticks, and long soak runs (at least 1,000,000 ticks for bounded-cost temporal paths).
- Contacts per tick: 1, 8, 32, 256 and 1,024; use larger pair batches only for pure geometry tests.
- Action queues: 1, 10, 100 and 1,000 pending/active actions, subject to documented scheduler limits.
- Persistence: repeated commits, restart/recovery, legacy JSON import, and concurrent readers/writers where supported.
- Determinism: same seed and same input sequence must produce identical authoritative snapshots and event ordering.

## Pass/fail criteria

A scenario passes only if all applicable checks hold:

- Correct authoritative state and expected event ordering.
- No duplicate or lost impact application.
- No cross-combatant ownership leakage.
- No action starts outside its authored window or bypasses scheduler commitment.
- No temporal clock regression.
- No stale transient data after its final consumer completes.
- Restarted state matches uninterrupted state where persistence is specified.
- No unbounded growth in retained objects across repeated completed operations.
- Benchmark results are recorded separately from correctness assertions; do not use noisy CI timing as a correctness threshold.

## Current baseline and interpretation

The repository's existing suite and current performance workflow provide a strong collection of focused tests plus spatial/geometry/SQLite stress coverage. They do **not** yet constitute one end-to-end test of every mechanic in a complete encounter. The matrix above is the audit contract for closing that gap without overstating current implementation or coverage.
