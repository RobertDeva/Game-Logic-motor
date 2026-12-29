# Player combat-survival save contract v1

**Status (29 December 2026):** domain contract, codec, modular repository, atomic loader/restorer and modular headless-runtime integration are implemented and integrated in main. Legacy JSON/SQLite constructors remain for compatibility; world persistence and deployment-wide legacy import/cutover are outside this integration.

## 1. Purpose and ownership

The player save may preserve the player's own survival resources at an authorized safe-save boundary. This state is owned by the player-character domain, not by an encounter and not by the enemy-combatant registry.

The contract is limited to values already represented by the combat resource model:
- ordered Vitality bars, including each bar's resource ID, current value and maximum;
- the player's Posture pool, including its resource ID, current value and maximum;
- owning PlayerCharacter ID;
- player-survival state revision.

The snapshot records the values presented by the domain at the time of the safe save. Persistence itself does not heal, refill, normalize, or otherwise alter any resource.

## 2. Safe-boundary semantics

A survival snapshot may be committed only as part of the same complete player .sav transaction as player.characters, player.souls and player.energies.

The existing lifecycle boundaries remain authoritative:
- SaveAtRest may commit only after the host authorizes the rest save;
- CompleteCombat may commit only after the host authorizes combat completion and all required encounter consequences have been delivered;
- no save is committed while combat is active;
- interruption, process termination, or disposal during combat leaves the last committed snapshot authoritative.

The save contract does not define what a rest point, healing action, defeat, resurrection, or combat completion does to Vitality or Posture. Those domain rules must update the in-memory player state before the host authorizes the boundary. The save layer stores the resulting values exactly; it does not invent those rules.

## 3. Explicit exclusions

The section must not contain:
- enemy or NPC combatant state;
- combatant participation/active flags;
- impact debt, debt capacity or decay timing;
- pressure-received flags;
- simulation instants, ticks or encounter clocks;
- scheduler, actions, phases, intentions, targets, spatial/contact state or tick journals;
- impact receipts, fingerprints, pending outbox entries or runtime checkpoints.

This is not a serialized CombatTemporalState. It is a player-owned projection of only the survival resources.

## 4. Proposed section identity and shape

- Section ID: player.combat-survival
- Schema version: 1
- Payload: array of unique player records, ordered deterministically by player ID.

Each record contains:
- playerId;
- revision;
- vitalityBars: ordered array of { id, current, maximum };
- posture: { id, current, maximum }.

The codec must validate non-empty and unique player IDs, unique resource IDs within a record, valid resource bounds, non-negative revisions, and the VitalityTrack invariant that only the active bar may be partially depleted. The posture resource ID must not collide with any Vitality bar ID.

The section is required in a new modular player snapshot once the runtime has migrated to this contract. Legacy import must be explicit and validated; missing legacy survival data must not be silently fabricated from enemy records.

## 5. Atomic integration requirements

The survival repository must participate in the same player-save aggregate and the same SaveSlotCommitCoordinator commit as the three existing player sections. It must not have its own transaction store or commit lifecycle.

The loader must decode and validate the complete survival section, verify that every record belongs to a saved PlayerCharacter, and prepare all domains before any live repository is replaced. The restorer must replace characters, wallets, energies and survival state atomically.

The modular headless runtime composes `JsonPlayerSaveStateStore` with an in-memory combat temporal store. `SaveAtRest` and `CompleteCombat` project player-owned Vitality/Posture into this section before one complete `.sav` transaction. Enemy combat state and encounter execution metadata remain transient. The modular runtime path does not dual-write the legacy aggregate. Existing JSON/SQLite constructors remain compatibility paths and require an explicit future migration plan; no legacy document is automatically treated as a modular `.sav`.

## 6. Acceptance tests

1. A round trip preserves all Vitality bars, their order and values, and the Posture pool exactly.
2. Invalid bounds, duplicate player IDs, duplicate resource IDs, unsupported schema versions and malformed Vitality tracks are rejected.
3. Survival records without a matching PlayerCharacter are rejected before any live state is replaced.
4. A complete player snapshot commits characters, Souls, energies and survival state in one transaction and one revision.
5. A denied safe-save decision or stale CAS leaves the previous complete snapshot unchanged.
6. An interrupted encounter does not commit combat-mutated survival values; the next session restores the last safe snapshot.
7. The player survival section never contains enemy records, encounter clocks, impact ledgers, outbox entries or runtime checkpoints.
8. The modular runtime does not dual-write to the legacy aggregate and modular .sav.
9. A resolved encounter captures the final player survival state in the same snapshot transaction.
10. Reattaching a player definition restores the saved survival resources only after validating the resource profile.

## 7. Scope boundary

This contract does not implement world persistence or enemy-position rollback. The future world system remains responsible for restoring only enemies that participated in an interrupted encounter to their pre-encounter positions. It also does not define healing, resurrection, death, or rest-point gameplay rules.


## 8. Compatibility boundary

The modular player-save loader requires the `player.combat-survival` section alongside characters, Souls and energies. A prior three-section modular snapshot without this section is rejected rather than silently assigned fabricated Vitality/Posture values. No automatic import from enemy combatant records is permitted. `LegacyPlayerSaveImporter` performs an explicit validated one-way import from supported legacy JSON/SQLite sources into a new modular `.sav` slot. PR #96 contains the modular headless-runtime integration; deployment-wide cutover remains per installation and requires backup plus validation of real archived saves where available.
