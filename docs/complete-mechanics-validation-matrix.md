# Complete mechanics validation matrix

**Baseline commit:** `4e161416d84636e27e7f31194401e14af8c8b4f6` (PR #88, #89, #91, #92, #94 y #95 integradas)  
**Last reconciled:** 29 December 2026  
**Purpose:** separate production implementation, focused tests, runtime integration evidence, stress evidence and designed-but-not-implemented mechanics. This matrix is a validation contract, not a claim that every proposed scenario has already been executed.

## Validation rules

1. A mechanic is implemented only when production code exists; a design document or authored asset alone is not runtime implementation.
2. A unit test proves only its tested contract.
3. An integration test must use production coordinators/runtime and assert authoritative outcomes.
4. Distinguish geometric contact from a caller-supplied/scheduled impact candidate.
5. Distinguish logical weapon-pose tracks from rendered skeletal animation.
6. Stress tests must assert correctness, determinism and bounded lifecycle behavior, not merely finish without throwing.
7. Never weaken assertions or invent gameplay rules to make a scenario pass.
8. A branch or open PR is not part of the baseline until merged.

## Implemented mechanics and evidence

| Area | Production implementation | Focused tests / evidence | Integration status and boundary |
|---|---|---|---|
| Character identity, classes and base attributes | PlayerCharacter, class defaults, attributes | PlayerCharacterTests, CharacterAttributesTests | Player instances participate in headless runtime tests. |
| Derived statistics | 54 typed outputs, dependency graph, projection cache | DerivedStatisticsCalculatorTests, DerivedStatisticsDependencyGraphTests, DerivedStatisticsProjectionCacheTests | Runtime consumers still need broader end-to-end invalidation coverage. |
| Actions, timelines and conditions | Definitions, timelines, validation and conditions | ActionDefinitionTests, CombatActionTimelineTests, CombatActionValidatorTests, ConditionSetTests | Scheduler/runtime covers scheduled execution and invalid windows. |
| Input interpretation and defensive intent | CombatActionInputRouter, Block interpreter | CombatActionInputRouterTests, CombatBlockInputInterpreterTests | Normalized commands and Block intent connect to scheduled runtime path; no physical device bindings. |
| Scheduler, commitment, queues and cancellation | Encounter action scheduler | CombatEncounterActionSchedulerTests, CombatActionConcurrencyOrderTests | PR #74 verifies committed Block and queued counterattack in a short exchange. |
| Offensive and defensive resolution | Offensive/defensive calculators and central impact resolution | OffensiveDamageCalculatorTests, DefensiveDamageCalculatorTests, CombatCalculationModuleTests | Integrated impact paths apply damage/mitigation. |
| Vitality, posture, pressure and recovery | Resource state, vitality tracks, posture pressure/recovery | CombatantResourceStateTests, PosturePressureAndRecoveryTests, DerivedPostureRecoveryCalculatorTests, VitalityTrackTests | PR #74 verifies held Block prevents Vitality loss and creates Posture pressure. |
| Vitality/Posture resonance | Impact resonance, conversion and debt | ImpactResonanceCalculatorTests, CombatResourceImpactApplierTests | Broader mixed-impact encounter coverage remains useful. |
| Weapon/body geometry | Body maps, contact geometry, swept queries and contact kinematics | CombatBodyCollisionMapTests, CombatGeometryContactDetectorTests, CombatGeometryQueryTests, CombatContactKinematicsTests, CombatContactPointVelocityTests, CombatContactRearmTrackerTests | PR #74 verifies a real geometric weapon-to-body first impact. Do not generalize to every scheduled impact path. |
| Weapon sweep sampling | Adaptive sweep sampling with relative motion | AdaptiveWeaponSweepSamplingTests | Fast contacts are sub-sampled under a configured cap; exceeding the cap fails explicitly. |
| Weapon movement and pose tracks | Movement profiles, pose tracks, weapon pose tracks | CombatWeaponMovementProfileTests, CombatWeaponPoseTrackTests, JsonWeaponMotionCatalogTests | Longsword asset contains 32 tracks and 1,354 exact keyframes at 60 Hz; not rendered animation. |
| Weapon-to-weapon contact and clash | Collision profiles, contact detector, deterministic clash resolver | CombatWeaponCollisionProfileTests, CombatWeaponToWeaponContactDetectorTests, CombatWeaponClashResolverTests | PR #73 exercises two active pose tracks through the headless clash path. No actor impulse, Vitality/Posture damage, disarm or persistent bind. |
| Weapon execution quality | Cut/execution quality validator | CombatWeaponExecutionQualityValidatorTests | Keep runtime-effect coverage distinct from validator unit coverage. |
| Impact resolution, batching and outbox | Coordinator, outbox and dispatcher | CombatImpactResolutionCoordinatorTests, CombatImpactOutboxDispatcherTests | PR #77 processes 32 impacts as one ordered batch and verifies retry does not duplicate committed effects. |
| Temporal and spatial simulation | Temporal coordinator, spatial simulation, simulation step | CombatTemporalCoordinatorTests, CombatSpatialSimulationTests, CombatSimulationStepCoordinatorTests | Existing stress tests cover spatial population scales up to 5,000; benchmark workflow measures up to 10,000. These are subsystem benchmarks, not full-world simulation. |
| Boss phase state | Boss phase state and resource impact application | BossPhaseStateTests, CombatResourceImpactApplierTests | PR #77 drives authored phase transitions to defeat; not full boss encounter orchestration. |
| Muertebendita execution | Execution resolver and coordinator | MuertebenditaExecutionResolverTests | PR #77 validates repeated execution chain on a resistant enemy. |
| Player defeat and resurrection | Defeat coordinator and resurrection state | PlayerDefeatCoordinatorTests, PlayerResurrectionStateTests, ResurrectionStateTests | PR #77 validates defeat, voluntary resurrection and later defeat. |
| Nemesis progression and presence | Progression, world presence and final execution coordinators | NemesisProgressionTests, NemesisWorldPopulationCoordinatorTests, NemesisWorldPresenceRegistryTests, NemesisFinalExecutionCoordinatorTests | PR #77 validates promotion/retirement relationships; full world encounter lifecycle remains open. |
| Energy pools and service | Energy state, resource pools and player energy service | PlayerEnergyStateTests, ResourcePoolTests, PlayerEnergyStateServiceTests | Full connection from skill execution through energy spending is not yet demonstrated. |
| Progression cost and wallet | Progression cost, Soul wallet and transaction services | ProgressionCostCalculatorTests, SoulWalletTests | Full level-up/reward loop still requires integrated coverage. |
| Combatant/weapon content catalogs | JSON profile, weapon-art and weapon-motion catalogs | JsonCombatantProfileCatalogTests, JsonWeaponArtCatalogTests, JsonWeaponMotionCatalogTests, LongswordMotionAssetTests | Authored data validation does not prove full skill-tree runtime. |
| Save persistence | Modular `.sav` snapshots with four player-owned domains, atomic commit, CAS, safe lifecycle, restart recovery and explicit JSON/SQLite legacy import | ModularPlayerCombatRuntimeStoreTests, JsonPlayerSaveStateStoreTests, PlayerSaveSnapshotLoaderTests, LegacyPlayerSaveImporterTests and related persistence suite | Implemented on PR #96 branch; PR remains open/draft. Legacy JSON/SQLite constructors remain compatibility paths. Not a complete world save; spatial/world state remains outside the player snapshot. |
| Architecture/data ownership | Ownership registry/guards and project boundaries | DataOwnershipRegistryTests, CombatantRegistrationOwnershipTests, ArchitectureBoundaryTests | Guards protect declared routes, not every mutation in the process. |
| Headless event memory retention | Sink headless uses a 256-result diagnostic queue and tracks only unacknowledged impact IDs | Sink/outbox acknowledgement and bounded-retention tests; PR #78 | Integrated in main. IDs are released after durable ACK; this is not a production Event Bus. Stress/soak coverage at larger impact volumes remains a separate validation task. |

## Integrated scenarios already demonstrated

### PR #73 — weapon clash runtime
Two active weapon pose tracks enter the headless spatial path and exercise weapon-to-weapon contact and clash resolution. This does not prove persistent binds, actor impulse or automatic counterattacks.

### PR #74 — two-player exchange
The first attack uses a weapon pose track and geometric weapon-to-body contact. The defender maintains Block; the runtime resolves the defensive intent, preserves Vitality, applies Posture pressure and respects the committed Block duration. The counterattack queues until Block completes and then damages the first combatant through the scheduled-impact path. The counterattack is **not** claimed to have used a second geometric sweep. This is a short exchange, not a complete duel.

### PR #77 — integrated mechanics campaign
Four scenarios validate:
1. Authored boss phase transitions driven by Vitality depletion through defeat.
2. Repeated Muertebendita executions against a resistant enemy and final Nemesis record retirement.
3. Player defeat, voluntary resurrection and promotion of the same Nemesis record after a later defeat.
4. Ordered processing/publication of 32 impacts and outbox retry without duplicate application.

These four scenarios do not complete the ten-scenario campaign proposed below.

## Designed, authored or partially implemented — not complete gameplay claims

- Full visual animation playback, rigging, rendering and animation blending.
- Full player level-up loop, skill-tree progression and all combat arts as executable runtime behavior.
- Full authored martial-arts repertoires beyond the validated longsword asset/runtime contracts.
- Runtime application/accumulation/resistance for poison, bleed, freeze and other status effects unless separately implemented and tested.
- Full dodge/jump spatial behavior, free locomotion and multi-layer root-motion blending.
- Persistent bind lifecycle, disarms, actor impulses and other clash consequences not implemented by the resolver.
- Full boss encounter orchestration, all boss behaviors and presentation transitions.
- Full Nemesis life cycle integrated with actual world encounters and persistent world actors.
- Complete world simulation, Event Bus production, reputation graph, territorial memory, quests and NPC dialogue reactions.
- Full save/load of equipment, inventory, skills, effects, companions, quests, reputation, spatial state and world.
- Cloud synchronization, distributed/multiprocess coordination and networked multiplayer.

## Remaining integrated validation campaign

1. **Long combat encounter:** repeated scheduled actions, geometric contacts, blocks, Posture recovery, defeat and resurrection.
2. **Multi-weapon exchange:** simultaneous weapon contacts, deterministic ordering, clash outcomes and legal action transitions.
3. **Martial-arts execution:** different authored repertoires, branch selection, valid transitions and contact/defense outcomes.
4. **Complete boss encounter:** connect authored phase state to actual attacks, vulnerability windows, transitions and execution eligibility.
5. **Combat-to-Nemesis world loop:** defeat memory, promotion, world presence, return encounter, final execution and persistence.
6. **Energy/statistics/skills:** attribute changes, derived projection, skill eligibility, energy spending and impact outcomes.
7. **Progression/economy:** level-up costs, Soul wallet, rewards and atomic save boundaries.
8. **Persistence recovery:** verify modular `.sav` restart from the last safe player snapshot, interruption discard, resolved-combat capture, stale CAS rejection and explicit legacy import. Do not treat interrupted encounters as deterministic continuations.
9. **Lifecycle/memory:** complete large numbers of impacts, clashes and actions; verify transient data releases after its final consumer.
10. **Long soak and determinism:** repeat identical seeded input streams over long tick runs and compare authoritative snapshots/event ordering.

## Stress dimensions

- Combatants: 2, 10, 100, 1,000, 5,000 and 10,000 where the subsystem supports scaling.
- Tick duration: short exchanges, 10,000 ticks and at least 1,000,000 ticks for bounded-cost temporal paths.
- Contacts per tick: 1, 8, 32, 256 and 1,024; larger batches only for isolated geometry tests where meaningful.
- Action queues: 1, 10, 100 and 1,000 subject to scheduler limits.
- Persistence: repeated modular `.sav` commits, slot switching, restart/recovery, interruption behavior, CAS conflicts and explicit JSON/SQLite legacy import.
- Determinism: same initial state and command sequence must produce identical authoritative state and event ordering.

## Pass/fail criteria

A scenario passes only when:
- Authoritative state and event ordering match the expected contract.
- No impact is duplicated or silently lost.
- Ownership does not leak between combatants.
- No action starts outside its authored window or bypasses scheduler commitment.
- Logical time does not regress.
- No unsupported clash consequence is applied.
- Restarted state matches uninterrupted state where persistence is specified.
- Transient data is not retained beyond its documented lifecycle.
- Benchmarks are reported separately from correctness assertions; noisy CI timing is not a correctness threshold.

## Current interpretation

The repository has focused unit coverage, spatial/geometry integration, a real two-player short exchange, weapon-clash runtime integration, four cross-system campaign scenarios, legacy SQLite/JSON persistence tests, modular `.sav` persistence/recovery tests and performance benchmarks. PR #96 remains open/draft; these SAVE-01 additions are branch evidence, not yet part of `main`. This is meaningful integration progress, but it is not one complete end-to-end test of every mechanic in a full game encounter or world simulation.


## Addendum — integración y nueva arquitectura (29 de diciembre de 2026)

### Integrado y validado en main

- Admisión de input del jugador COMBAT-010 y separación entre política de admisión, scheduler del encuentro y runtime compartido de acciones.
- Coordinador genérico de ejecución de acciones y contrato de entrega de eventos de timeline.
- Contratos de checkpoint y ciclo de vida del host SAVE-01.
- Sistema independiente de guardado modular .sav, CAS por revisión, escritura atómica y lease exclusivo de slot.
- Importación legacy explícita JSON/SQLite sin convertir esas rutas en el backend del nuevo runtime.
- Movimiento direccional continuo relativo al facing, normalizado con decimal y subordinado a root motion.

### Sigue sin estar implementado

- Barrido general de cuerpo contra obstáculo con primer tiempo de contacto y normal fiable.
- Respuesta física de movimiento y deslizamiento iterativo.
- Máquina de estados de locomoción, transiciones contextuales y fórmulas de movimiento completas.
- Grafo authored de movimiento, A*, navegación local y evitación entre agentes.
- Pipeline general del mundo, Event Bus de producción, snapshot global para renderer y persistencia espacial.

La CI posterior al merge de main completó Restore, Build, Test y benchmarks en la ejecución 52575153624. Esta evidencia valida el árbol integrado, no la implementación de los sistemas que siguen marcados como pendientes.
