# SQLite game-save storage v1

## Decision

SQLite is the durable storage backend for game-save state. One database can contain multiple independent save slots. A slot stores the complete versioned game-save document as one payload, so combat temporal state, player characters, Soul wallets, player energy pools, committed impact IDs, and the pending impact outbox retain the existing aggregate transaction boundary.

Authored/static JSON content is unchanged. Files such as `content/weapon-arts/longsword.v1.json` and `content/weapon-arts/longsword.motion.v1.json` remain JSON content assets and are not imported into the save database.

## Storage model

The infrastructure creates the `GameSaveSlots` table:

| Column | Meaning |
| --- | --- |
| `SlotId` | Stable slot identifier and primary key |
| `PayloadJson` | Complete versioned save document |
| `Revision` | Monotonically increasing slot revision |
| `UpdatedAtUtc` | UTC timestamp of the last committed write |

Outside combat, every mutation serializes the complete current document and commits it in one SQLite transaction. During combat, mutations remain in memory and durable writes are suspended. `CompleteCombat()` commits the final resolved snapshot; `SaveAtRest()` commits at a rest point and is rejected during combat. Writes use revision compare-and-swap. If another runtime instance has changed the slot since it was opened, the stale writer is rejected; callers must reopen the slot rather than overwrite newer state.

WAL mode, foreign-key enforcement, and a bounded busy timeout are enabled. The current storage adapter intentionally keeps the existing versioned document serializer and schema migration logic, rather than splitting the authoritative aggregate into independently committed tables.

## API

The existing JSON runtime constructor remains available for compatibility:

```csharp
new HeadlessCombatRuntime(jsonSavePath, ticksPerSecond);
```

SQLite is selected explicitly with a database path and slot ID:

```csharp
new HeadlessCombatRuntime(databasePath, slotId, ticksPerSecond, legacyJsonPath: oldSavePath);
```

The lower-level store can be opened directly:

```csharp
new SqliteCombatTemporalStateStore(databasePath, slotId, legacyJsonPath);
```

Slot IDs must be non-empty, contain no surrounding whitespace, and be at most 128 characters. The default slot name for direct store construction is `default`.

## Legacy JSON import

When the selected SQLite slot does not yet exist and a legacy JSON path is supplied:

1. The old file is read without modification.
2. The existing versioned JSON loader validates and restores the complete document, including supported schema versions 1–8.
3. Only after successful validation is the original payload inserted into the new slot in a SQLite transaction.
4. The old JSON file is retained as a backup; it is never deleted automatically.
5. Subsequent writes target SQLite. An already existing slot is never overwritten by a legacy file.

An invalid or unsupported legacy document therefore does not create a partially imported slot.

## Scope and limitations

- The JSON payload is an internal serialization format inside SQLite, not a second active file-based persistence backend.
- This migration does not change domain or application repository contracts.
- Existing single-file JSON storage remains available for compatibility and legacy tests.
- Slot listing, deletion, duplication, cloud synchronization, and cross-device conflict resolution are not part of this storage adapter's first version.
- A stale runtime instance receives an explicit write conflict. Automatic in-memory merge/reload is intentionally not attempted because merging authoritative combat state would be unsafe.
