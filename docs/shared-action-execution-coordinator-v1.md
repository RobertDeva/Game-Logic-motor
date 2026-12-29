# Shared Action Execution Coordinator v1

**Status (29 December 2026):** implemented and integrated in main through PR #91 as part of the stacked chain #88/#89/#91/#92/#94/#95.

## Purpose

Introduce the missing application boundary between subsystem requests and the shared deterministic action runtime. The coordinator is generic infrastructure for Mythical Exodus; it is not a combat scheduler and does not replace subsystem-owned admission rules.

## Ownership

- **Request adapter:** translates an input or intent into `ActionExecutionRequest`.
- **Admission policy:** evaluates whether the action may start now. It owns any deferred/pending intent state and its persistence.
- **ActionExecutionCoordinator:** validates the request, asks the policy for a decision, and starts admitted actions in the shared runtime.
- **ActionExecutionRuntime:** remains the sole owner of the shared logical clock, active execution instances, monotonic identities and timeline-event outbox.
- **Subsystem consumers:** interpret timeline markers and apply domain effects.

## Contract

`IActionAdmissionPolicy.Evaluate` returns one of:

- `Admit`: the coordinator starts the action in the runtime.
- `Defer`: the coordinator does not start or retain it; the policy is responsible for retaining or discarding the intent.
- `Reject`: the coordinator does not start or retain it.

The coordinator never creates a FIFO, retries deferred requests, chooses priorities, cancels existing actions, or interprets action kinds. Policies are supplied per submission, so the coordinator does not own or cache subsystem policy state.

For subsystem adapters that already performed an atomic admission decision and reserved an action identity, `StartAdmitted` routes that approved start through the same coordinator while consuming the reserved identity. This keeps admission ownership in the subsystem and execution ownership in the shared runtime.

## Atomicity

The coordinator delegates admitted starts to `ActionExecutionRuntime.Start`, whose start operation commits the execution identity, active execution and start-tick timeline markers as one runtime mutation. Deferred and rejected requests do not mutate the runtime.

An admission policy should make `Evaluate` a decision-only operation. If it needs to mutate its own pending state, that transition must be explicitly managed by its subsystem adapter/policy so it can be checkpointed with the host's existing transaction boundary.

## Combat integration boundary

Combat remains the first concrete subsystem and keeps COMBAT-010, combat action kinds, compatibility rules, cancellation rules and player input semantics in its existing combat application types. The combat scheduler now routes the final admitted start through `ActionExecutionCoordinator.StartAdmitted`; it still performs the combat-specific admission checks and updates its combat metadata under the existing notification/checkpoint boundary. Thus combat uses the shared execution boundary without moving COMBAT-010 into generic code.

## Non-goals

- No generic command queue.
- No global action priority table.
- No movement, traversal, interaction, NPC/AI or ability implementation.
- No animation playback, hitbox generation or engine dependency.
- No new persistence format; the runtime and subsystem policies remain persisted by the existing host checkpoint.

## Validation

The coordinator tests cover admitted, deferred and rejected requests, policy substitution, actor validation, and the invariant that non-admitted requests do not mutate runtime state. Full validation must include the repository's .NET 8 Release build, complete test suite and benchmarks.
