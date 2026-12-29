# SQLite game-save storage v1 — ruta heredada de compatibilidad

> **Estado actualizado (17 de diciembre de 2026):** este documento describe la ruta histórica SQLite de `JsonCombatTemporalStateStore`. No describe el backend del runtime modular SAVE-01 integrado en main. La ruta modular utiliza archivos JSON `.sav` por slot mediante `JsonFileSaveTransactionStore`.

## Decision

SQLite remains a supported legacy compatibility backend. One database can contain multiple independent legacy save slots. This path stores the historical shared document, including the legacy aggregate and its combat temporal data. It is not used by the modular player-owned `.sav` runtime.

Authored/static JSON content is unchanged. Files such as `content/weapon-arts/longsword.v1.json` and `content/weapon-arts/longsword.motion.v1.json` remain JSON content assets and are not imported into the save database.

## Storage model

The infrastructure creates the `GameSaveSlots` table:

| Column | Meaning |
| --- | --- |
| `SlotId` | Stable slot identifier and primary key |
| `PayloadJson` | Complete versioned save document |
| `Revision` | Monotonically increasing slot revision |
| `UpdatedAtUtc` | UTC timestamp of the last committed write |

Every mutation serializes the complete current document and commits it in one SQLite transaction. Writes use revision compare-and-swap. If another runtime instance has changed the slot since it was opened, the stale writer is rejected; callers must reopen the slot rather than overwrite newer state.

WAL mode, foreign-key enforcement, and a bounded busy timeout are enabled. The current storage adapter intentionally keeps the existing versioned document serializer and schema migration logic, rather than splitting the authoritative aggregate into independently committed tables.

## API

The existing JSON runtime constructor remains available for compatibility:

```csharp
new HeadlessCombatRuntime(jsonSavePath, ticksPerSecond);
```

The legacy SQLite path is selected explicitly with a database path and slot ID:

```csharp
new HeadlessCombatRuntime(databasePath, slotId, ticksPerSecond, legacyJsonPath: oldSavePath);
```

The lower-level store can be opened directly:

```csharp
new SqliteCombatTemporalStateStore(databasePath, slotId, legacyJsonPath);
```

Slot IDs must be non-empty, contain no surrounding whitespace, and be at most 128 characters. The default slot name for direct store construction is `default`.

## Legacy JSON import into the SQLite compatibility path

When the selected SQLite slot does not yet exist and a legacy JSON path is supplied:

1. The old file is read without modification.
2. The existing versioned JSON loader validates and restores the complete document, including supported schema versions 1–8.
3. Only after successful validation is the original payload inserted into the new slot in a SQLite transaction.
4. The old JSON file is retained as a backup; it is never deleted automatically.
5. Subsequent writes target SQLite. An already existing slot is never overwritten by a legacy file.

An invalid or unsupported legacy document therefore does not create a partially imported slot.

## Scope and limitations

- The JSON payload is an internal serialization format inside the legacy SQLite document; it is separate from the modular `.sav` format.
- This migration does not change domain or application repository contracts.
- Existing single-file JSON and SQLite storage remain available for compatibility and legacy tests. The modular `.sav` runtime is the current SAVE-01 path.
- Slot listing, deletion, duplication, cloud synchronization, and cross-device conflict resolution are not part of this storage adapter's first version.
- A stale runtime instance receives an explicit write conflict. Automatic in-memory merge/reload is intentionally not attempted because merging authoritative combat state would be unsafe.
