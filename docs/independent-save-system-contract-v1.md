# Independent save system and data transaction contract — v1

**Status:** independent contract and atomic JSON `.sav` adapter implemented; host integration and authoritative safety contracts remain open.

## 1. Responsibility boundary

`MythicalExodus.SaveSystem` is an independent subsystem. It has no project references to Domain, Application, Headless, Infrastructure, a game engine, or any gameplay subsystem.

It owns:
- save-slot identity at the storage boundary;
- the versioned save-document envelope;
- opaque section storage;
- serialization/storage adapters (implemented in Infrastructure, without adding gameplay dependencies);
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

## 6. Operational persistence and interrupted combat

Operational diagnostics, integrity records, and idempotency metadata may use a separate persistence boundary and namespace. They are never returned by `ISaveTransactionStore.LoadAsync`.

**No operational record may reconstruct or resume an interrupted combat encounter.** In particular, active actions, pending player intents, spatial combat snapshots, pending combat ticks, encounter phases, or a combat clock must not be loaded as a continuation after process interruption. The next player session starts from the last committed safe player snapshot; the interrupted encounter is discarded.

Idempotency and outbox guarantees apply to work that has been durably committed. Combat mutations that were not part of a completed safe snapshot are not replayed as player progress after interruption. Diagnostic records may explain what happened, but they are not executable recovery instructions.

## 7. Deliberate non-goals

This contract now has an Infrastructure adapter, `JsonFileSaveTransactionStore`, that writes complete versioned snapshots as atomic `.sav` files and enforces monotonic revision compare-and-swap. The adapter is not yet wired into the Headless host: character, wallet, energy, and other authoritative gameplay sections still use the legacy shared store. SAVE-01 also still requires authoritative world/encounter safety contracts, host-owned section export/import, and an explicit migration policy for legacy documents. Those remain required before SAVE-01 can be declared complete.

## 8. Propiedad y exportación de secciones

La capa SaveSystem ofrece `ISaveSectionExporter` y `SaveSectionExportRegistry` como frontera de exportación por subsistema. Cada propietario declara un identificador estable, una versión de esquema y exporta su propio payload JSON. El registro rechaza IDs duplicados, versiones inválidas y payloads indefinidos, y produce una colección ordenada determinísticamente.

Este mecanismo prepara la composición del snapshot completo sin trasladar la interpretación de los datos al almacén. No serializa directamente objetos runtime ni reemplaza todavía los repositorios heredados. Tampoco implementa la restauración: cada propietario deberá aportar un importador versionado y una fase de validación/preparación antes de que el host cambie el estado activo. La integración de producción debe mantener una única fuente durable y no hacer dual-write entre el almacén heredado y `.sav`.

## 9. Coordinación de commits completos

`SaveSlotCommitCoordinator` conecta el registro de exportadores con `ISaveTransactionStore`. Lee la revisión actual del slot, solicita la exportación de todas las secciones y envía una única transacción completa con compare-and-swap. Si otro escritor cambia el slot mientras se exportan las secciones, el conflicto se devuelve al host; el coordinador no reintenta con una revisión nueva, porque eso podría ocultar estado de subsistema obsoleto.

El coordinador no decide cuándo es seguro guardar. Solo debe invocarse después de que el host haya autorizado el límite seguro de SAVE-01. La autoridad y la composición del host siguen pendientes de integración.

