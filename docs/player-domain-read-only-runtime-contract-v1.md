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

## Soul wallet commands and known gap

- The runtime exposes wallet reads only.
- Attribute-purchase debits remain inside the existing atomic progression transaction.
- A public credit command is intentionally not added until the reward boundary can authenticate a reward result (combat, exploration, services, commerce, achievement, or other authorized source).
- Initial wallet creation is also not exposed as an arbitrary-balance public operation. The runtime must gain an explicit character-creation/bootstrap contract before that operation is made public.

## Compatibility and trust boundary

- `ISoulWalletRepository` and `IPlayerEnergyStateRepository` remain mutable persistence contracts for the trusted application/infrastructure composition and legacy storage implementations.
- Legacy JSON/SQLite store APIs are not made safe for untrusted plugins or scripts by this change. They remain host-owned compatibility surfaces.
- The runtime's internal repository access used by tests is assembly-internal and is granted only to `MythicalExodus.Domain.Tests`.
- This change closes direct mutation through the public `HeadlessCombatRuntime` wallet/energy properties. It does not claim that reward credits, character bootstrap, consumable restoration, rest authorization, or specialization authorization are complete.

## Required follow-up

1. Introduce host-owned character bootstrap that creates the player character, initial zero-balance wallet, and energy state from the derived resource profile as one lifecycle operation.
2. Introduce typed reward receipts and an authorized wallet-credit command; do not accept arbitrary caller-provided balance snapshots.
3. Replace caller booleans in energy rest/unlock commands with host authority contracts that query current rest-point and completed-specialization facts.
4. Coordinate consumable restoration with an authoritative inventory-consumption result.
5. Ensure each host implementation of `IPlayerEnergyMutationAuthority` reads authoritative world/mission state and cannot be satisfied by UI flags or caller assertions.
6. Add bypass tests for each command before exposing it to plugins, mods, or other untrusted consumers.
