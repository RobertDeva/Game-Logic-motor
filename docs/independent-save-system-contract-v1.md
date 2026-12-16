# Independent save system and data transaction contract — v1

**Status:** architectural contract introduced; concrete storage adapter and host integration remain separate work.

## 1. Responsibility boundary

`MythicalExodus.SaveSystem` is an independent subsystem. It has no project references to Domain, Application, Headless, Infrastructure, a game engine, or any gameplay subsystem.

It owns:
- save-slot identity at the storage boundary;
- the versioned save-document envelope;
- opaque section storage;
- serialization/storage adapters (implemented separately);
- atomic transaction semantics and revision conflict reporting.

It does not own:
- player, combat, inventory, progression, world, quest, or reputation rules;
- encounter lifecycle or safe-state decisions;
- runtime checkpoints, journals, action queues, or diagnostic snapshots;
- construction or restoration of gameplay objects.

## 2. Data exchange

The host coordinates a save operation. Each participating gameplay subsystem exports its own persistent data into a `SaveSectionData` value with:
- a stable `SectionId`;
- its own positive `SchemaVersion`;
- a JSON `Payload`.

The save system treats each payload as opaque JSON. It does not deserialize it into gameplay types, inspect its properties, invoke subsystem methods, or apply it to the game.

During loading, the save system returns a `SaveSnapshot` containing the same section identities, versions, and payloads. The host routes each section to its owning subsystem, which validates and applies its own data.

A missing or unknown section is a host compatibility decision; the save system does not invent defaults or silently discard sections.

## 3. Transaction contract

`SaveTransaction` represents a complete replacement of one slot, not a sequence of independently persisted subsystem writes.

- All supplied sections belong to one logical save revision.
- The store commits all sections and metadata atomically, or commits nothing.
- `ExpectedRevision = null` means create only if the slot does not exist.
- A numeric expected revision means compare-and-swap against that exact current revision.
- A conflict returns `RevisionConflict`; the previous snapshot remains unchanged.
- A successful commit returns the new monotonically increasing revision.
- Section IDs are unique within a transaction and are ordered ordinally for deterministic output.
- Section payloads are copied on input so callers cannot mutate the transaction after creation.

The transaction is a complete replacement snapshot. A subsystem that does not contribute a section is not implicitly deleted by a patch operation: the host must include every persistent section that belongs in the new snapshot.

## 4. File format

The canonical logical document is JSON. The player-facing file extension is `.sav`. The save system must not persist runtime object graphs, memory references, engine handles, or operational checkpoint data in this document.

## 5. Safe-save authorization

The save system deliberately has no dependency on a game-specific save policy. The host must authorize saving before constructing and submitting a transaction. For Mythical Exodus, the approved SAVE-01 rule remains: no player-resumable save during combat; interruption during combat returns to the last safe committed save.

The host must not infer safety from an empty action scheduler or an empty temporal-combatant collection. The authoritative encounter lifecycle and safe-world-state contracts remain host responsibilities.

## 6. Operational persistence

Operational combat checkpoints and journals remain in their own persistence boundary and namespace. They are never returned by `ISaveTransactionStore.LoadAsync` and must never be used as player-facing continue data.

This contract does not delete, disable, or weaken operational checkpoint recovery, impact idempotency, or outbox delivery.

## 7. Deliberate non-goals

This change introduces the independent data contract only. It does not claim SAVE-01 complete, implement a `.sav` file adapter, migrate the existing shared JSON document, change runtime startup restoration, or redirect existing character/wallet/energy writes. Those require the host lifecycle and safe-state contracts documented in `save-01-host-lifecycle-contract-v1.md`.
