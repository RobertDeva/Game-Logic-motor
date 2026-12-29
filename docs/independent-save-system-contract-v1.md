# Independent save system and data transaction contract — v1

**Status (29 December 2026):** independent SaveSystem contracts, atomic JSON `.sav` adapter and modular Headless runtime integration are implemented and integrated in main. The production world adapter and deployment-wide legacy cutover remain outside the current implementation.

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

`JsonFileSaveTransactionStore` is wired into the modular headless runtime through `ModularPlayerSaveRuntimeFactory` and `ModularPlayerCombatRuntimeStore`. It writes complete versioned `.sav` snapshots with atomic file replacement and revision CAS. The player-owned snapshot includes characters, Souls, energies and combat survival. The host still supplies authoritative world facts through `IHeadlessPlayerSaveSafetyState`; world persistence and deployment-wide legacy cutover remain outside this integration.

## 8. Propiedad y exportación de secciones

La capa SaveSystem ofrece `ISaveSectionExporter` y `SaveSectionExportRegistry` como frontera de exportación por subsistema. Cada propietario declara un identificador estable, una versión de esquema y exporta su propio payload JSON. El registro rechaza IDs duplicados, versiones inválidas y payloads indefinidos, y produce una colección ordenada determinísticamente.

El registro compone el snapshot completo sin trasladar la interpretación de los datos al almacén. Los codecs player-owned implementan exportación, validación y reconstrucción tipada; `PlayerSaveSnapshotLoader` prepara los cuatro dominios antes de restaurarlos. El runtime modular usa una única fuente durable `.sav` y no hace dual-write con los almacenes heredados.

## 9. Coordinación de commits completos

`SaveSlotCommitCoordinator` conecta el registro de exportadores con `ISaveTransactionStore`. Lee la revisión actual del slot, solicita la exportación de todas las secciones y envía una única transacción completa con compare-and-swap. Si otro escritor cambia el slot mientras se exportan las secciones, el conflicto se devuelve al host; el coordinador no reintenta con una revisión nueva, porque eso podría ocultar estado de subsistema obsoleto.

El coordinador no decide cuándo es seguro guardar. Solo se invoca después de que `IPlayerSaveSafetyAuthority` autorice el límite SAVE-01. `CreateModularWithWorldSafety` enlaza la autoridad al ciclo de vida del runtime y a los hechos del host; el host sigue siendo responsable de proveer hechos autoritativos reales.

## 10. Player-owned section codecs and validated restore

The Infrastructure layer defines stable schema-v1 sections for `player.characters`, `player.souls`, `player.energies` and `player.combat-survival`. Their payloads are explicit data-transfer records containing player identity, class and original/current attributes, wallet balance/revision, and all six energy pools with maxima, current values, unlock flags and revision. Runtime object graphs are not serialized.

`PlayerSaveSectionCodec` exports these sections through the subsystem-owned exporter contract and validates them back into domain objects. It rejects wrong section IDs, unsupported schema versions, duplicate identities, invalid entity IDs, invalid player classes and domain-invariant violations. `PlayerSaveSnapshotLoader` requires all four sections, checks game identity and cross-validates that every wallet, energy and survival record belongs to a saved character before returning a prepared restore bundle. It does not mutate live repositories during decoding.

`IPlayerSaveStateRestorer` defines the atomic replacement boundary for a fully validated restore. `JsonPlayerSaveStateStore` implements the three player repositories, that restorer contract and the save lifecycle over `.sav` transactions. Repository mutations remain session-local until an authorized rest boundary or resolved-combat boundary. A failed authorization or revision conflict does not advance the durable snapshot. The store retains the revision loaded at session start and commits with that exact compare-and-swap token; it does not reload a newer revision and overwrite it with stale in-memory state.

## 11. Host-owned save safety

`HeadlessPlayerSaveSafetyAuthority` evaluates two separate facts: encounter resolution and world-mutation stability for combat completion; and absence of combat, a safe rest point, resolved encounter state and world-mutation stability for rest saves. The modular factory `HeadlessCombatRuntime.CreateModularWithWorldSafety` binds this authority to the modular runtime's own combat lifecycle. The legacy `CreateWithWorldSafety` factory remains associated with the legacy JSON path. If the world provider denies completion, the combat boundary remains active.

The world adapter remains responsible for implementing `IHeadlessPlayerSaveSafetyState` from authoritative simulation state. A UI rest-menu flag or scheduler emptiness is not an acceptable substitute.

## 12. Explicit integration boundary still open

El constructor modular `HeadlessCombatRuntime(saveDirectoryPath, slotId, ticksPerSecond, safetyAuthority)` compone `ModularPlayerCombatRuntimeStore`: los dominios player-owned usan `.sav`, mientras el estado temporal del encuentro permanece en memoria. Los constructores legacy JSON/SQLite siguen disponibles para compatibilidad y rollback; no se realiza dual-write. `TryCommitPlayerProgression` está restringido a un límite seguro de descanso autorizado (devuelve false durante combate o ante denegación/CAS obsoleto). Primero confirma el snapshot player-owned y después aplica la transición temporal bajo el gate compartido del runtime; la comprobación previa del snapshot y la exclusión de mutaciones concurrentes protegen esa secuencia.

La integración modular SAVE-01 y sus pruebas están implementadas en la rama PR #96. El trabajo de despliegue pendiente incluye validar archivos legacy reales cuando estén disponibles, ejecutar backup/importación/cutover por instalación y suministrar hechos autoritativos reales del mundo. Esta PR no implementa persistencia del mundo ni rollback espacial de enemigos.
