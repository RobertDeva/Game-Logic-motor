# Player-domain read-only runtime contract v1

## Purpose

The headless runtime is an integration boundary, not a general-purpose persistence API. Consumers that only need to inspect player-owned domains must not receive the mutable repositories used internally by persistence and transaction coordinators.

## Public read surfaces

- `HeadlessCombatRuntime.SoulWallets` exposes `ISoulWalletReader`.
- `HeadlessCombatRuntime.PlayerEnergies` exposes `IPlayerEnergyStateReader`.
- The runtime returns private read-only adapters, not the underlying repository instances; casting either public property back to a mutable repository is therefore not possible.
- The read interfaces expose only single-record and collection queries.
- The underlying repositories continue to implement the read interfaces, so storage and save-section exporters do not need duplicate query adapters.

## Energy commands exposed by the runtime

- `SpendPlayerEnergy` delegates to the runtime-owned `PlayerEnergyStateService`, which applies domain validation and a revision-checked repository transition.
- The service itself and its persistence repository are not exposed as public runtime properties. Its raw `CommitTransition` entry point is assembly-internal, so consumers must use the validated commands rather than submit arbitrary domain snapshots.
- Consumable restoration is deliberately not surfaced yet: the inventory/consumable authority needed to prove that the item was consumed is not implemented.
- Rest restoration and specialization unlock are exposed as runtime commands only when the host injects `IPlayerEnergyMutationAuthority`. That authority evaluates the player-specific safe-rest and completed-specialization facts; caller-supplied booleans are no longer accepted.
- When no energy authority is configured, both commands fail closed. The legacy constructors remain usable for combat/spending, but cannot authorize rest restoration or specialization unlock.
- Maximum reconfiguration remains part of the atomic attribute-progression transaction, not an ordinary energy command.

## Soul wallet commands and reward receipts

- The runtime exposes wallet reads and `CreditSoulReward`; it does not expose a raw wallet repository or a balance-replacement command.
- `CreditSoulReward` is available only when the runtime is composed with both a receipt-capable modular save transaction store and an injected `ISoulRewardAuthority`. Legacy JSON/SQLite constructors fail closed with `souls.reward.authority_unavailable`.
- `SoulRewardReceipt` carries a submission receipt ID, canonical reward-event ID, player ID, typed source (`Combat`, `Boss`, `Exploration`, `Service`, `Commerce`, or `Achievement`) and positive amount.
- The host authority must verify the claim against an authoritative reward event and return its canonical event ID. Caller-created receipt data is a claim, not proof; the service replaces the caller's proposed event ID with the host-returned canonical ID before committing.
- `SoulRewardService` verifies host authorization, reads the current wallet, derives the credit through `SoulWallet.TryCredit`, and submits an expected/updated wallet pair.
- `JsonPlayerSaveStateStore.TryCommitSoulReward` checks player ownership, exact expected wallet snapshot, next wallet revision, exact receipt amount, absence of an active encounter, receipt-ID uniqueness and canonical reward-event-ID uniqueness. A caller cannot replay one event with a different receipt ID if the host authority maps both claims to the same canonical event. It commits the wallet and receipt in the same complete `.sav` transaction; a stale session or replay leaves both unchanged.
- Reward receipts are stored in the optional `player.soul-reward-receipts` save section. Older snapshots without that section load with an empty receipt ledger. Once present, the ledger is retained even if a character is deleted, so deleting/recreating a character cannot erase prior receipt IDs.
- Attribute-purchase debits remain inside the existing atomic progression transaction. Arbitrary initial wallet creation remains a trusted bootstrap operation, not a public reward command.

## Compatibility and trust boundary

- `ISoulWalletRepository` and `IPlayerEnergyStateRepository` remain mutable persistence contracts for the trusted application/infrastructure composition and legacy storage implementations.
- Legacy JSON/SQLite store APIs are not made safe for untrusted plugins or scripts by this change. They remain host-owned compatibility surfaces.
- The runtime's internal repository access used by tests is assembly-internal and is granted only to `MythicalExodus.Domain.Tests`.
- This change closes direct mutation through the public `HeadlessCombatRuntime` wallet/energy properties. Reward credits now have an authorized, receipt-backed modular transaction path. Modular player creation also atomically creates the character, an explicitly initialized Soul wallet, and energy pools from derived resource statistics. This does not implement the actual host reward-event authority, consumable restoration, or production world/mission authority.

## Required follow-up

1. Define and implement an explicit migration/bootstrap policy for legacy characters that have no persisted energy state.
2. Implement the production `ISoulRewardAuthority` against the combat/exploration/service/commerce/achievement event systems. It must bind one canonical receipt ID to one event and reject altered amounts, source changes and alternate IDs for an already-consumed event.

4. Coordinate consumable restoration with an authoritative inventory-consumption result.
5. Ensure each host implementation of `IPlayerEnergyMutationAuthority` reads authoritative world/mission state and cannot be satisfied by UI flags or caller assertions.
6. Keep bypass tests for host event forgery, duplicate reward IDs, alternate receipt IDs for the same canonical event, stale sessions and failed durable commits before exposing commands to plugins, mods or other untrusted consumers. Current coverage includes unauthorized claims, duplicate receipt replay after restart, alternate-ID replay rejection, stale-session rollback, backward compatibility for old snapshots and rejection by the legacy JSON runtime.


## Atomic player bootstrap (18 December 2026)

HeadlessCombatRuntime.CreatePlayerCharacter is now the modular runtime entry point for creating a player-owned aggregate. The application service uses the approved class baseline and derives the six energy maxima from the current derived-statistics calculator. It commits the character, Soul wallet and energy state in one .sav transaction.

The initial Soul balance is a required host argument; no unapproved starting amount is embedded in the service. Existing PlayerEnergyState.Create semantics apply: Aura, Mana and Prana start full; Natural Energy, Astral Power and Abyssal Energy remain locked at zero current value. Legacy JSON/SQLite runtimes reject this command.

Remaining work: production world/mission authority, host-derived initial values for specialization unlocks, atomic inventory-backed consumable restoration, and a migration/bootstrap policy for older characters without energy records.
