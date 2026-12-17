# SAVE-01 — Modular player-save migration design v2

**Status:** corrected target architecture for PR #96. This document supersedes the six-section target proposed in v1. It does not declare SAVE-01 complete.

## 1. Governing rule

The recoverable player save protects confirmed player progression. It does not preserve the execution of a combat encounter and must not become a vehicle for restoring an interrupted battle.

The persistent world is a separate domain. Its model has not yet been developed for Mythical Exodus, so this migration must not invent world snapshots, enemy spawn records, spatial persistence, a world clock, or world-event journals.

## 2. Current implementation — legacy transitional store

The headless runtime currently constructs JsonCombatTemporalStateStore and shares it across player repositories, combat temporal state, the save transaction port, the operational checkpoint port, and the save lifecycle.

Its legacy document currently contains:
- player characters;
- Soul wallets;
- player energy pools;
- combatant temporal resources and statistics;
- impact idempotency receipts and pending impact outbox entries;
- simulation time metadata and runtime checkpoint JSON.

Writes are held in memory during an active combat boundary, and the last durable document remains unchanged until an authorized safe boundary. A new runtime session does not rehydrate the operational checkpoint as executable encounter state.

**Important limitation:** the constructor still loads legacy combatant temporal records and impact-ledger metadata from that shared document. The current runtime has therefore not yet achieved the target separation described below. The old document is a transitional implementation detail, not the definition of the future player save. Do not claim that all enemy combatant state is already discarded on restart.

Do not split the existing legacy atomic write path or introduce dual-write while the replacement aggregate is incomplete.

## 3. Target recoverable player snapshot

The modular .sav player slot is a complete, versioned snapshot committed atomically through ISaveTransactionStore with the retained revision token (CAS).

The player-owned sections currently defined and supported by codecs are:

| Section | Owner | Contents |
|---|---|---|
| player.characters | Character subsystem | Character identity, class, initial attribute baseline, current attributes and lifecycle state |
| player.souls | Economy subsystem | Soul balance and wallet revision |
| player.energies | Resource subsystem | Aura, Mana, Prana and unlocked higher-energy pools, with revisions |
| player.combat-survival | Player combat-survival domain | Ordered Vitality bars and the Posture pool, with resource IDs, current/maximum values and a player-state revision |

The modular JsonPlayerSaveStateStore now exports and restores these four player-owned sections through one SaveSlotCommitCoordinator transaction and one CAS revision. The loader validates all four sections and verifies that survival records belong to saved PlayerCharacters.

### Production runtime integration remains a cutover gap

The player combat-survival domain contract, section codec, modular repository, atomic restorer and loader integration are implemented. The production HeadlessCombatRuntime still uses the legacy temporal store as its source of truth, however; the modular repository is not yet wired to the runtime's player combat resource mutations or runtime factory.

Do not switch production persistence or dual-write the legacy aggregate and .sav. The legacy store remains the only production source of truth until the runtime can restore and capture all four player-owned domains through this single modular transaction. Do not solve this by copying every combatant into the player save.

## 4. Data that must not be part of the recoverable player save

The following are not player progression sections and must not be exported into the player .sav:

- enemy combatant vitality/posture and other encounter-temporal state;
- enemy participation/active markers;
- impact receipts and request fingerprints belonging to an encounter;
- pending combat-impact outbox envelopes;
- encounter simulation clock/tick metadata;
- scheduler queues, action instances, phases, intentions and targets;
- spatial/contact/collision state and pending tick journals;
- runtime checkpoints or any state from which an interrupted encounter could be reconstructed.

The exploratory codecs CombatantSaveSectionCodec and CombatImpactLedgerSaveSectionCodec are not part of the target player-save contract. They must not be registered in the player .sav exporter registry or used by the production player-save loader. Their existence is not approval to persist these sections. Revisit or remove them when the runtime migration reaches that work item.

## 5. Interrupted encounters and future world persistence

When a session is interrupted during combat, the next session loads the last safe player snapshot. The interrupted encounter is discarded and never resumed.

The approved future-world rule is:
- enemies that participated in the interrupted encounter return to the positions they occupied immediately before that encounter began;
- this is a rollback of that encounter's unconfirmed world mutations, not a global reset of every enemy;
- previously confirmed world changes and consequences of completed encounters remain intact.

The persistent world system has not yet been developed. Consequently, this document does not prescribe a world schema or claim that enemy positions can already be restored. When world persistence is designed, it must own the pre-encounter reference state or provide an equivalent transactional rollback boundary. The player .sav must not be expanded with ad hoc enemy-position records to compensate for the absence of a world model.

## 6. Impact idempotency and event delivery

Impact idempotency is needed while processing a combat session, but it does not make the interrupted encounter recoverable.

- During an encounter, impact receipts, fingerprints and pending delivery data are transient to that encounter/runtime session.
- On interruption, unconfirmed impact mutations and their encounter-local idempotency metadata are discarded together.
- On normal resolution, required consumers must finish applying the encounter's definitive consequences before the host authorizes the safe player-save boundary.
- If the future world/event architecture requires durable retry after encounter resolution, that mechanism must be owned by the world/event subsystem and must not be represented as a resumable combat ledger inside the player save.

The world event journal and its delivery guarantees are not designed by this document. Do not create a speculative durable outbox section in the player .sav.

## 7. Operational diagnostics

Operational logs may record that an encounter was interrupted and may help diagnose faults. They must be physically or logically separate from the recoverable player snapshot and must never be used to resume an encounter.

A new runtime session starts with empty scheduler, action, spatial, contact and pending-tick execution state. Diagnostic data is observational only.

## 8. Migration sequence

### Phase A — establish player-owned contracts
1. Keep the three existing player codecs as the current .sav section set.
2. Define and implement the player combat-survival persistence contract separately from enemy combatant temporal state.
3. Identify and route every player progression mutation through one authorized safe-save boundary.
4. Keep enemy/world persistence outside the player-save migration until the world model exists.

### Phase B — compose one atomic player snapshot
1. Implement one aggregate player-save runtime store for the player-owned sections.
2. Register only approved player-owned exporters.
3. Commit the complete snapshot once through SaveSlotCommitCoordinator.CommitAtRevisionAsync.
4. Retain the revision loaded at session start; reject stale sessions through CAS.
5. Validate all required player sections and cross-section ownership before replacing live player state.
6. Do not dual-write to the legacy document and .sav.

### Phase C — remove legacy coupling safely
1. Inventory every consumer of JsonCombatTemporalStateStore, including player combat-survival state and enemy combatant temporal state.
2. Split player-owned persistent values from encounter/world-owned transient values without losing required player progression.
3. Ensure enemy encounter-temporal state is not restored as a continuation of an interrupted encounter.
4. Keep any required diagnostics in a separate non-restorable channel.
5. Import only validated player-owned domains into .sav; do not import enemy combatant state, encounter ledgers, pending outbox envelopes or runtime checkpoints.
6. Verify parity for all player-owned data before switching the runtime factory.
7. Remove the legacy production path only after integration and interruption tests pass.

## 9. Required acceptance tests

- The player .sav contains only approved player-owned sections: characters, Souls, energies and player combat-survival.
- Any future player combat-survival section has explicit player ownership and does not include enemy combatant records.
- An interruption leaves the last safe player snapshot unchanged.
- No encounter execution state, enemy temporal state, impact ledger or runtime checkpoint is loaded from the player .sav.
- An interrupted encounter is never resumed.
- Once the world model exists, an interrupted encounter restores participating enemies to their pre-encounter positions without resetting unrelated enemies or undoing previously confirmed world changes.
- A normally resolved encounter commits definitive world consequences through the future world owner before the player save is authorized.
- Safe-save denial and CAS conflicts cannot replace the last confirmed player snapshot.
- Invalid player sections fail before any live player state is replaced.
- No production path dual-writes the legacy store and .sav.

## 10. Cutover rule

SAVE-01 is not complete until the player-owned persistence contracts are complete, the player combat-survival gap is resolved, all writes pass through one authorized atomic player-save boundary, and the runtime no longer restores enemy/encounter-temporal data as player progress.

The current isolated combatant and impact-ledger codecs do not satisfy this rule and are not part of the player-save target. The persistent world and enemy-position rollback remain future work for the world-system phase.


## Implementation update — player-scoped combat persistence

The production headless runtime now opens the legacy temporal store with the explicit `playerOnlyPersistence` policy. In this mode:
- only combat temporal records whose entity IDs have a persisted `PlayerCharacter` owner are written and restored;
- legacy enemy/NPC combatant temporal records are discarded when the player runtime opens the slot and are excluded from subsequent durable writes;
- encounter-local impact receipts/fingerprints, pending impact outbox entries and runtime checkpoint JSON are not restored or exported;
- the safe player snapshot retains the player's own temporal combat values in the same legacy atomic document, preserving the existing character/wallet/energy/player-combat transaction boundary;
- `CompleteCombat` is rejected while impact outbox deliveries remain pending, and a new encounter cannot begin with undelivered entries.

This is the compatibility path for existing JSON/SQLite saves. New hosts can use the modular `HeadlessCombatRuntime(saveDirectoryPath, slotId, ticksPerSecond, saveSafetyAuthority)` constructor or `CreateModularWithWorldSafety`. That composition uses `JsonFileSaveTransactionStore` for the player `.sav` and `InMemoryCombatTemporalStateStore` for encounter execution. It does not dual-write the legacy aggregate. The legacy constructors remain available for existing installations and must be migrated explicitly; the world and enemy spatial rollback are still not implemented.


## Implementation update — player combat-survival section

- Added the domain projection PlayerCombatSurvivalState, containing only the owning player ID, Vitality/Posture resources and a revision.
- Added IPlayerCombatSurvivalStateRepository and PlayerCombatSurvivalSectionCodec for the versioned player.combat-survival section.
- JsonPlayerSaveStateStore now exports and restores the survival section together with characters, Souls and energies in one complete snapshot transaction.
- PlayerSaveSnapshotLoader requires the section, validates its schema/domain invariants and rejects records without a matching PlayerCharacter before any state is restored.
- The atomic restorer replaces all four domains together. Tests cover exact Vitality/Posture round-trip, malformed Vitality tracks, duplicate player records, orphan ownership and one-transaction persistence.
- The modular runtime path is now connected: `ModularPlayerCombatRuntimeStore` composes the player `.sav` repositories/lifecycle with an in-memory combat temporal store and in-memory operational checkpoints.
- `HeadlessCombatRuntime` exposes a modular constructor and a `CreateModularWithWorldSafety` factory. The latter binds save authorization to the host's authoritative world-safety provider.
- At `SaveAtRest` and `CompleteCombat`, the adapter captures only combatant records whose IDs have a persisted `PlayerCharacter`, projects Vitality/Posture into `player.combat-survival`, then commits all four player-owned sections through the same `SaveSlotCommitCoordinator` transaction.
- Enemy temporal records, impact receipts/outbox, logical encounter clock and runtime checkpoints remain in memory and are never exported to the player `.sav`. Disposing an interrupted session therefore leaves the prior durable player snapshot untouched.
- `CombatantRegistrationService` restores the saved survival projection when the player re-enters combat, validating the resource profile against the authoritative definition.
- Attribute progression now has a modular `IGameSaveTransactionStore` implementation that commits character, Souls, energy and updated survival projection in one CAS snapshot; the runtime adapter serializes this with the in-memory combat-state transition.
- Legacy JSON/SQLite constructors remain as compatibility paths. The modular path is integrated and tested, but a deployment-wide cutover/import of existing legacy saves and future world-owned enemy-position rollback remain separate tasks; SAVE-01 must not be marked globally complete until those are resolved.

## Explicit legacy import procedure — 2026-12-17

- `LegacyPlayerSaveImporter` provides an explicit one-way import into a new modular player `.sav` slot.
- `ImportJsonFile` reads an existing legacy JSON document without writing to it.
- `ImportSqliteSlot` reads an existing SQLite slot through a read-only SQLite connection. It does not create a missing source slot or migrate a JSON file into SQLite.
- The existing legacy schema loader validates supported document versions (1–9). Its player-only policy removes enemy/NPC combatant records before projection.
- Characters, Soul wallets and energy states are imported as player-owned domains. Combatant records are projected only to the owning player's Vitality bars and Posture pool; enemy state, impact receipts/fingerprints, outbox, simulation clock, active markers and runtime checkpoints are not copied.
- A legacy document with pending undelivered impact-outbox entries is rejected before target creation. Orphan wallets or energy states are rejected.
- The importer refuses to replace an existing `.sav` slot. A concurrent slot creation is still protected by the target store's revision/CAS commit.
- All imported domains are committed once as the complete four-section player snapshot through the target store's authorized `SaveAtRest` boundary. A denied authorization or failed CAS cannot publish a partial snapshot.
- The source file/database is preserved. Import is opt-in and is not silently performed by normal runtime startup.

This procedure is a migration tool, not a deployment-wide cutover: legacy constructors remain available, the caller must choose the source and target slot explicitly, and the world-owned enemy-position rollback remains outside SAVE-01 until the world persistence model exists.

**Legacy-data limitation:** this importer can only transfer the last durable document that actually exists. It cannot reconstruct an earlier safe snapshot if a pre-SAVE-01 build had already overwritten it with mid-combat data. The importer therefore does not claim retroactive recovery; installations with uncertain legacy integrity require a separate recovery decision rather than an assumed-safe conversion.

The importer starts `player.combat-survival` at its own revision baseline (`0`); it does not carry forward the legacy combatant revision, because that counter also tracked encounter-temporal changes and is not the revision history of the new player-owned projection.

## Import compatibility hardening — 2026-12-17

Before any target slot is created, the importer now recalculates the current resource contracts from each persisted character's actual class/attribute state and checks:

- Aura, Mana, Prana and all higher-energy pool maxima against the current derived-statistics contract. Current values and specialization unlock flags are retained; only profile maxima are compared.
- Posture resource identity and maximum against the deterministic player resource definition.
- Vitality resource IDs and maxima against the valid remaining suffix of the character's current Vitality profile. This allows bars already consumed in the legacy encounter to remain consumed, but rejects a changed/incompatible profile.
- Imported player combat-survival revision is initialized at `0`; the legacy combatant revision is deliberately not reused because it also counted encounter-temporal changes.
- Empty legacy documents with no player characters are rejected rather than producing a successful but unusable empty `.sav` slot.

These checks run before constructing the target transaction store. A mismatch is a hard import failure that preserves the legacy source and does not publish a target `.sav`. Tests cover an upgraded character whose legacy resource profile still reflects the old attributes, the imported revision baseline, and an old schema-v5 document with no player characters.

## Controlled cutover checklist (not yet executed)

1. Back up the original legacy JSON file or SQLite database outside the target save directory and record a cryptographic hash.
2. Ensure the source is at a safe rest boundary; the importer rejects an active combat lease and any pending impact outbox deliveries.
3. Select the legacy source format/path/slot and a distinct, previously unused modular target slot. Never point the importer at the legacy source as its target.
4. Run the explicit importer with the host's real `IPlayerSaveSafetyAuthority`; do not use a permissive test authority in production.
5. Verify imported counts and open the new `.sav` with `PlayerSaveSnapshotLoader`; verify character IDs, attributes, wallets, energy current/max/unlock state, and Vitality/Posture current/max values.
6. Launch the modular runtime against the new target slot and verify the player can be registered with the restored resource profile. Exercise a safe save, resolved combat commit, and interrupted-combat restart.
7. Keep the original source untouched and retained through acceptance. Do not delete or overwrite legacy saves as part of import.
8. Only after per-installation acceptance may the host configuration be switched to the modular runtime. Keep the legacy constructor available for rollback until the cutover has been explicitly accepted.

This checklist is an operator procedure, not an automatic migration. No bulk migration, automatic startup conversion, or removal of legacy constructors is included in PR #96. The cutover remains blocked on CI for the current HEAD and host-level acceptance against representative real legacy save fixtures.


## Import-source concurrency hardening — 2026-12-17

The explicit legacy importer now acquires the same exclusive per-source combat/save lease used by the legacy runtime before reading either source format, and holds it through validation and target commit. This prevents an import from racing an active encounter or a concurrent safe-save write and guarantees that the imported JSON/SQLite payload is one stable source snapshot. The lease is released in a finally path on success or failure. If another runtime owns the source lease, import fails before creating the target .sav.

The JSON source lease uses the legacy file's .combat.lock path. The SQLite source lease uses the database path plus the same stable SHA-256 slot-key suffix used by the runtime. The source payload/database remains unchanged; the lock is coordination metadata, not a migration write.

Regression tests cover rejection while either source lease is held. The importer remains explicit and one-way; no startup conversion or cutover is enabled.


## Legacy schema compatibility matrix — 2026-12-17

The importer compatibility boundary is now covered against all nine legacy schema versions. Historical schema evolution confirms that player-character records first appear in v6; Soul wallets first appear in v7; player energy pools first appear in v8; v9 is the current legacy document schema. Therefore:

| Legacy schema | Player data available to import | Import policy |
|---|---|---|
| v1–v5 | No persisted PlayerCharacter records | Reject before target creation; do not manufacture an empty player save |
| v6 | Player characters and any associated player combat-survival state | Import available player-owned data; wallet/energy sections remain empty |
| v7 | v6 domains plus Soul wallets | Import characters, wallets and available survival state |
| v8 | v7 domains plus player energy states | Import characters, wallets, energies and available survival state |
| v9 | Current legacy domain set, plus later encounter metadata | Import only the approved player-owned domains; discard encounter-only metadata |

`LegacyPlayerSaveImporterTests.ImportHandlesEverySupportedLegacySchemaWithoutChangingSource` builds downgraded JSON fixtures by removing fields absent from each historical schema, then checks the expected import/rejection behavior and source-file SHA-256 equality. Build and Test passed for commit `89dfa70`; performance benchmarks were still running at the time this note was written. This is schema-shape compatibility coverage using generated fixtures, not a claim that production player saves from every historical release have been sampled. Real archived saves should still be included in the final cutover rehearsal.
