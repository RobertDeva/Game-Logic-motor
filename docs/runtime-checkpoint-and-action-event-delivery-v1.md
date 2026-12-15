# Runtime checkpoint and action-event delivery contract v1

**Status:** architectural decision recorded on `feature/runtime-checkpoint-delivery-contract-v1`.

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

The checkpoint is persisted with the save document. JSON storage writes the complete versioned document through an atomic replacement; SQLite commits the document and revision in one transaction.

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

The runtime checkpoint already carries pending event batches, so a second outbox persistence mechanism is not required.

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
