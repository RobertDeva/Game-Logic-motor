# Capsule-versus-box sweep v1

## Purpose and boundary

This increment introduces the first environment-collision query for locomotion. It is independent of weapon/body contact detection and does not alter combat hit resolution, the action scheduler, continuous movement input, root motion, persistence or the runtime tick order.

The query accepts a world-space capsule, a requested linear displacement and a stationary axis-aligned box. It returns the earliest contact within that displacement, or no hit. It does not move the capsule or decide how the host should respond.

## Geometry contract

- Coordinates and dimensions use the existing `CombatVector3` and decimal arithmetic.
- The box is defined by inclusive world-space minimum and maximum corners and requires positive extent on all three axes.
- The capsule has the existing positive radius and finite centerline segment.
- During one query the capsule translates linearly without rotating; the obstacle is stationary.
- A contact normal points outward from the obstacle toward the capsule.
- Contact time is normalized to `[0, 1]` over the requested displacement.
- Initial touching or penetration is reported at time zero and marked `StartedOverlapping`.
- A zero displacement returns only an initial overlap; a separated capsule produces no hit.
- Contact point is diagnostic geometry. The normal and time fraction are the primary response inputs.

## Minkowski interpretation

The capsule radius is treated as a spherical Minkowski expansion around its centerline. The query computes the closest distance between the translated centerline segment and the original box. This preserves the rounded corners of the true box-plus-sphere expansion. It deliberately does not replace that rounded expansion with a larger axis-aligned box, which would create false-positive corner contacts.

The closest segment-to-box point is found by partitioning the segment parameter at each coordinate crossing of a box face. Within each interval, the squared distance is a quadratic and its minimum is evaluated analytically. Distance over a linear translation against a convex box is convex; a deterministic bounded minimization locates the minimum distance over the tick, followed by bisection to find the first radius crossing. Search loops have fixed upper bounds and use decimal arithmetic.

## Initial-overlap normal

When the centerline is already inside the box, the closest-point vector cannot define a normal. The query chooses the nearest box face with a stable tie order: X-, X+, Y-, Y+, Z-, Z+. The resulting normal points toward that exit face. This is a geometric fallback only; depenetration amount and policy remain the caller's responsibility.

## Explicit non-goals

- No sliding, projection of remaining displacement, bounce, friction or surface material response.
- No multiple-obstacle iteration or contact manifold aggregation.
- No rotating capsule sweep or moving obstacle.
- No broad-phase index or world geometry repository.
- No player body dimensions, traversal profiles or locomotion state transitions.
- No changes to weapon/body sweeps or combat contacts.

## Validation

The headless tests cover face contact, rounded corner contact, edge contact, vertex contact, initial penetration, initial tangency, a clear miss, zero displacement, deterministic repeated results and invalid box bounds.

## Acceptance caveat

The result is an earliest contact estimate to the precision of bounded decimal minimization and bisection, not a symbolic closed-form time of impact. Before using it as the authoritative response boundary, CI and additional numerical edge-case tests must pass. A later increment should add multi-box scenarios and movement response only after this detector's contract is stable.
