# SAVE-01 — Modular runtime migration design v1

Status: implementation design for PR #96. This document does not declare the migration complete.

## 1. Current source of truth

The headless runtime currently constructs `JsonCombatTemporalStateStore` and passes the same instance to:

- `ICombatTemporalStateStore`
- `IPlayerCharacterRepository`
- `ISoulWalletRepository`
- `IPlayerEnergyStateRepository`
- `IGameSaveTransactionStore`
- `ICombatRuntimeCheckpointStore`
- `IGameSaveLifecycle`

This is an important property: character progression, Soul wallets, energy pools, combatant temporal state, impact idempotency receipts/fingerprints, and pending impact outbox entries are currently committed through one atomic legacy document. Do not split these writes across independent stores.

During an active encounter, `Persist` intentionally returns without writing. Runtime mutations remain in memory. A successful, host-authorized safe boundary writes one complete document. Process interruption therefore leaves the last safe durable state intact.

## 2. Target player snapshot

The modular `.sav` slot must become the only player-recoverable durable snapshot. It is a complete replacement snapshot committed once through `ISaveTransactionStore.CommitAsync` and the retained revision token (CAS).

Required domain sections:

| Section | Owner | Contents |
|---|---|---|
| `player.characters` | Character subsystem | Character identity, class, initial attribute baseline, current attributes, lifecycle state |
| `player.souls` | Economy subsystem | Soul balance and wallet revision |
| `player.energies` | Resource subsystem | All six energy pools, unlock flags and revision |
| `combatant.temporal` | Combat subsystem | Vitality bars, posture, resource maxima/statistics, impact debt, debt capacity/decay, last processed tick, pressure marker, combatant revision and participation state |
| `combat.impact-ledger` | Combat subsystem | Committed impact IDs and request fingerprints, plus pending outbox envelopes required for idempotent event delivery |
| `world.clock` | Simulation/host subsystem | Last committed simulation instant and tick-rate contract needed to interpret combatant temporal timestamps |

The exact section schemas must be versioned and owned by the subsystem that defines their meaning. The save system stores them as opaque JSON.

The player snapshot must not contain scheduler queues, action execution instances, spatial simulation caches, collision/contact trackers, pending tick journals, pending retry delegates, or other in-flight encounter execution state.

## 3. Impact ledger semantics

The impact ledger is consistency metadata, not a resumable combat encounter.

- The impact state mutations, committed impact ID, fingerprint and outbox envelope are created by one impact transaction in memory.
- They become durable together only when the complete safe player snapshot is committed.
- A pending outbox entry must survive a restart after that safe snapshot so delivery can be retried without applying damage again.
- A committed impact ID must remain associated with its fingerprint. Reuse with different content is an integrity error; reuse with identical content is a successful no-op.
- Acknowledging delivery removes the pending outbox entry in a subsequent complete safe snapshot; it must not erase the committed receipt/fingerprint.
- If the process stops during an active encounter, both the encounter's uncommitted combatant mutations and its uncommitted impact ledger mutations are discarded together. No partial impact receipt or outbox item may leak into the last safe snapshot.

Do not persist operational delivery attempts as a player save unless they are required to guarantee exactly-once state application. Delivery remains at-least-once with stable IDs and consumer idempotency; the outbox is acknowledged only after all required consumers accept the event.

## 4. Operational diagnostics

Operational logs and diagnostic checkpoints belong to a separate operational store or append-only log stream. They may help diagnose a crash but must never be used to resume an interrupted encounter.

A new runtime session must continue to initialize scheduler, action, spatial, contact and pending-tick state from an empty session baseline. The previous runtime checkpoint must not be loaded as executable state.

## 5. Migration sequence

### Phase A — complete the codecs and restoration contracts

1. Add the combat impact-ledger section codec, including strict validation for duplicate/empty IDs, missing fingerprints, duplicate outbox IDs, and malformed envelopes.
2. Add a world-clock section codec with monotonic tick validation and a validated tick-rate value.
3. Add explicit import/restore ports owned by the combat and simulation subsystems. A codec alone is not a restoration implementation.
4. Validate all required sections and cross-section identity relationships before mutating any live repository.

### Phase B — compose one aggregate runtime store

1. Implement one runtime aggregate that exposes the existing repository and combat ports while holding the domain sections in one in-memory session.
2. Register all required exporters in one `SaveSectionExportRegistry`.
3. Route every durable boundary through one `SaveSlotCommitCoordinator.CommitAtRevisionAsync` call.
4. Retain the revision loaded at session start; never reload a fresh revision immediately before commit to conceal stale state.
5. On a CAS conflict, preserve the in-memory session as uncommitted and report the conflict. Do not silently retry against the new revision.
6. Keep combat mutation writes volatile while combat is active. A completed encounter or safe rest must export every required section and atomically commit one snapshot.
7. Ensure impact state, idempotency receipt, fingerprint and outbox are exported from the same aggregate state observed by the other sections. No dual-write to the legacy document and `.sav`.

### Phase C — legacy migration and cutover

1. Read and validate the legacy document without modifying or deleting it.
2. Convert every authoritative player/combat domain into the corresponding versioned sections.
3. Preserve impact IDs, fingerprints and pending outbox entries exactly; preserve revisions and the simulation clock.
4. Commit the complete converted snapshot to a new `.sav` slot using an absent-slot CAS expectation.
5. Re-open the new slot through the production loader and compare the restored domain state with the validated legacy source.
6. Only after parity tests pass, switch the runtime factory to the aggregate `.sav` implementation.
7. Keep legacy read/import support for a compatibility window. Do not delete or rewrite the source legacy file as part of import.

## 6. Required acceptance tests

- A safe-rest snapshot contains all six required sections and is committed in one transaction.
- A combat interruption discards character, wallet, energy, combatant, clock and impact-ledger mutations made after the last safe snapshot.
- A completed encounter commits all required sections exactly once.
- A world-safety denial leaves the previous durable snapshot and retained revision unchanged.
- A CAS conflict cannot overwrite another session's newer snapshot.
- A pending outbox entry survives restart and is redelivered without applying its impact a second time.
- An acknowledged outbox entry remains represented by its committed ID/fingerprint receipt.
- A legacy import preserves all player/combatant state and impact ledger metadata, and does not resume runtime checkpoints.
- Invalid or missing required sections fail before any live state is replaced.
- No production path dual-writes the legacy document and the `.sav` slot.

## 7. Cutover rule

The legacy runtime store may be removed from production construction only when Phases A–C and every acceptance test above are complete. Until then it remains the runtime's authoritative atomic store. The current isolated combatant codec is progress toward this design, not evidence that the runtime has migrated.
