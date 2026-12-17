# Runtime checkpoint and action-event delivery contract v1

**Status update (17 December 2026):** this document records the operational checkpoint contract of the legacy JSON/SQLite runtime. Its statements that SAVE-01 is not enforced apply to those legacy constructors. The modular runtime introduced by PR #96 uses a player-owned `.sav` snapshot and an in-memory encounter store; it does not restore operational checkpoints or resume interrupted combat.

## Current ownership

The shared `ActionExecutionRuntime` owns the deterministic action clock, active executions, monotonic execution/event identities, external identity reservations, and its pending timeline-event outbox. Its `CaptureState` / `RestoreState` contract includes pending events and reservations.

The current headless combat composition root owns the consistency boundary for combat. Its persisted runtime checkpoint combines:
- combat scheduler state;
- shared action runtime state;
- spatial simulation state;
- weapon-impact ledger and contact-rearm state;
- pending combat tick journal;
- legacy and player admission-policy state;
- authored weapon-motion asset identities.

The checkpoint is currently serialized inside the same versioned durable document used by the game-save stores. JSON storage atomically replaces that document; SQLite commits the document and revision in one transaction. The headless runtime loads this checkpoint during construction and restores active scheduler/action state from it.

## SAVE-01 — safe player saves

**Authoritative rule:** the player-resumable game state must not be saved while combat is active. Saving becomes available only after combat has ended and the player is in a safe state. If the process closes or is interrupted during combat, the next launch must recover the last safe player save, never resume from the middle of that combat.

Internal runtime checkpoints used for deterministic simulation, tests, or diagnostics are a separate concern. They must not become player-resumable save points.

### Current implementation gap

For the legacy JSON/SQLite composition, SAVE-01 is **not enforced by that persistence architecture**: the checkpoint is stored in the shared game-save document and restored at startup, so it can restore active combat state. This legacy limitation does not describe the modular `.sav` runtime added in PR #96, which excludes the operational checkpoint and starts encounter execution in memory from a fresh session.

A simple guard around `SaveRuntimeCheckpoint` is not a sufficient fix. The same durable document also contains combat temporal state, logical time, committed impact identities, pending impact outbox entries, player records, wallets, and energy state. Runtime combat operations write to this shared document as part of their consistency and idempotency contracts. Disabling those writes without introducing a separate safe-save boundary would risk breaking combat processing and durable impact recovery; it would also not provide a previous safe snapshot to restore.

### Required architecture before SAVE-01 can be marked implemented

1. Introduce an explicit player-save lifecycle/boundary that knows whether combat is active and whether the player is in a safe state. Enforce it below the UI, at the application/persistence boundary.
2. Keep the last safe, player-resumable save separate from operational combat persistence and diagnostic/runtime checkpoints.
3. Do not load an operational combat checkpoint as a player save on normal game startup.
4. On interruption during combat, restore the last safe player snapshot. Do not resume active actions, pending combat ticks, or a mid-combat world state.
5. Preserve whatever internal durable journal is genuinely required for atomic impact processing, deduplication, and diagnostics, but isolate it from the player-resumable save lifecycle.
6. Define how the post-combat safe state is committed atomically, including combatant resources, player progression, wallet, energies, and the relevant world state available at that stage.

### Required tests

- A save request during active combat is rejected and does not modify the last safe save.
- A save request after combat has ended but before the player reaches a safe state is rejected.
- A save is accepted only after combat has ended and the safe-state condition is satisfied.
- Restart after simulated interruption during combat restores the previous safe save, not the operational combat checkpoint.
- Operational checkpoint/journal recovery cannot expose a player-facing resume-from-combat path.
- Existing impact idempotency, outbox, revision-conflict, and runtime determinism tests continue to pass.

**Historical acceptance rule for the legacy path:** do not claim that these legacy constructors enforce SAVE-01. The modular `.sav` implementation and its tests are documented in `save-01-host-lifecycle-contract-v1.md` and `save-01-modular-runtime-migration-v1.md`; world persistence and per-installation legacy cutover remain separate.

## Decision: do not add a generic checkpoint coordinator yet

Keep checkpoint composition at the game-host/composition-root boundary for now. The current repository has one concrete headless combat host and no second independently checkpointed gameplay host that demonstrates a repeated orchestration problem.

A generic participant registry, reflection-based snapshot bag, or universal checkpoint coordinator would introduce ordering, schema, identity and restore-dependency abstractions without a second real use case.

When another independently stateful subsystem is introduced, extend the host-owned checkpoint explicitly and test:
1. one consistent logical instant across participating state;
2. deterministic capture and restore ordering;
3. rejection of mismatched subsystem clocks/revisions;
4. backward-compatible schema migration;
5. all-or-nothing durable save behavior.

Only consider a reusable coordinator after at least two real hosts or subsystem compositions share the same proven lifecycle.

## Action timeline outbox delivery

`ActionTimelineEventOutboxDispatcher` delivers one complete pending event batch per action instance. The consumer contract requires a durable atomic commit and deduplication by event sequence. The dispatcher acknowledges the complete batch only after `Commit` returns successfully.

Delivery is **at least once**, not exactly once:
- If a consumer fails before committing, its batch remains pending.
- If a consumer commits durably but the process fails before the runtime checkpoint containing the acknowledgement is saved, the batch can be delivered again after restore.
- Therefore consumers must persist processed event sequence identities in the same transaction as their domain effects.
- A failed batch stops the current dispatch pass; earlier successfully committed batches remain acknowledged, and later batches are not attempted.

The runtime checkpoint already carries pending event batches, so a second outbox persistence mechanism is not required. This operational delivery guarantee must be retained independently of the player-save rule above.

## Integration boundary

The generic dispatcher is not yet wired into `HeadlessCombatRuntime`. That is deliberate: no concrete combat consumer contract currently maps authored action marker IDs to authoritative combat effects. Wiring a placeholder consumer would silently discard or misinterpret game events.

Before integrating a consumer:
1. define the authoritative meaning and payload requirements of each combat marker;
2. identify the owning domain/application service for its effect;
3. make the effect and processed-sequence record one durable transaction;
4. define behavior for unknown marker IDs (fail closed; never silently acknowledge);
5. add retry, duplicate-delivery and crash-window tests;
6. integrate dispatch at a documented point in the combat tick lifecycle.

## Validation added

A dispatcher test now covers a partially successful pass: the first batch is committed and acknowledged, the second fails, and only the failed and later batches remain pending. Existing runtime tests already cover checkpoint round-trip of pending events and external identity reservations.
