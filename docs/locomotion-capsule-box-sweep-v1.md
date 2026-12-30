# Capsule-versus-box sweep and single-contact response v1

## Purpose and boundary

This increment introduces an isolated environment-collision query for locomotion and a separate single-contact movement response. It is independent of weapon/body contact detection and does not alter combat hit resolution, the action scheduler, continuous movement input, root motion, persistence or the runtime tick order.

The query accepts a world-space capsule, a requested linear displacement and a stationary axis-aligned box. It returns the earliest contact within that displacement, or no hit. The response resolver consumes one hit and returns the accepted displacement after removing movement directed into that contact plane. Neither type mutates an entity or integrates with the runtime.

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

## Single-contact movement response

`CombatCapsuleMovementResponseResolver` receives the requested displacement and one detected hit:

1. It accepts the fraction of movement up to first contact.
2. It computes the unconsumed displacement.
3. It removes only the component of that remainder directed into the obstacle (negative dot product against the outward normal).
4. It preserves tangential movement and movement directed away from the obstacle.

This is the geometric basis for sliding along one contact plane. The resolver does not apply a skin offset, friction, bounce, or depenetration. If the sweep starts overlapped, it still removes inward motion but leaves positional correction to a separate policy.

## Initial-overlap normal

When the centerline is already inside the box, the closest-point vector cannot define a normal. The query chooses the nearest box face with a stable tie order: X-, X+, Y-, Y+, Z-, Z+. The resulting normal points toward that exit face. This is a geometric fallback only; depenetration amount and policy remain the caller's responsibility.

## Simultaneous contact manifold projection

`CombatCapsuleMovementContactManifoldResolver` adds a pure geometric projection for a set of simultaneous contact planes. Given a requested remaining displacement and outward contact normals, it finds the closest displacement satisfying a non-inward dot product against every plane. It enumerates independent active constraint sets of up to three planes, which is sufficient for a three-dimensional displacement, and checks each candidate against the full contact set. Normals are normalized, deduplicated and sorted before evaluation so input order and duplicate contacts do not change the result. This handles orthogonal wall corners and three-plane corners without sequential projection order bias. It does not discover contacts, choose a time-of-impact group, move the capsule, or iterate across separate collision times.

## Bounded multi-obstacle movement solve

`CombatCapsuleMovementSolver` composes the sweep query and simultaneous-manifold projection without mutating entity state:

1. It queries every supplied stationary box for the current remaining displacement.
2. Contacts whose normal does not oppose the requested motion are ignored. This prevents a time-zero tangent or separating contact from trapping the loop.
3. It finds the earliest blocking time and groups contacts within a fixed (10^{-18}) time-fraction tolerance.
4. It advances only to that time, projects the remaining displacement against the whole simultaneous contact set, and repeats from the translated capsule.
5. The loop is bounded by a caller-selectable positive contact-iteration limit (default: eight).

The result separates applied displacement from unresolved displacement and reports a terminal status. Reaching the iteration limit never silently applies the unresolved remainder. A positive initial penetration is reported as `InitialPenetrationRequiresDepenetration` and causes no speculative positional correction. Initial tangency is allowed to proceed when motion is tangent or separating; inward motion is treated as a blocking contact.

This is still a narrow-phase solver over an explicitly supplied obstacle collection. It does not provide broad-phase acceleration, moving obstacles, depenetration, friction, bounce, skin width, or world/runtime integration. The obstacle collection must represent a stable snapshot for the duration of the solve.

## Conservative depenetration candidate resolver

`CombatCapsuleDepenetrationResolver` is a separate, pure policy for correcting an already-overlapping capsule against a stable snapshot of stationary AABBs. It does not run as part of the normal movement solve and does not mutate the capsule, obstacles or entity state.

The resolver queries each obstacle at zero displacement and derives an escape candidate from every positive-penetration contact normal and depth. It evaluates individual candidates, pairwise sums (to handle common two-plane corners), and the combined candidate. Candidates are deduplicated, sorted deterministically by squared length and then lexicographically, and validated by querying the corrected capsule against every obstacle. Candidate generation is capped by a caller-selectable positive limit (default: 256), preventing unbounded pair-combination growth. A positive separation margin (default 0.001 world units) avoids returning a marginal tangent.

The result is one of:

- `AlreadySeparated`: no positive penetration was found; correction is zero.
- `Resolved`: a candidate was validated against the complete obstacle snapshot; the caller may apply that correction atomically.
- `NoValidatedCandidate`: the bounded candidate set did not find a correction that clears every obstacle; correction is zero and the caller must not move the capsule on the basis of this result.

This is deliberately a conservative candidate search, **not a globally minimal-translation solver** for arbitrary unions of rounded obstacle volumes. Candidate sums can over-correct, and configurations requiring a more complex combination may return `NoValidatedCandidate`. In particular, opposing obstacles or narrow gaps can make a valid escape impossible. The resolver never falls back to sequential pushes or reports success without full-set validation. A future exact minimum-translation solver would need a separate optimization design and proof.

## Explicit non-goals

- No broad-phase index or persistent world obstacle repository.
- No rotating capsule sweep or moving obstacle.
- No broad-phase index or world geometry repository.
- No player body dimensions, traversal profiles or locomotion state transitions.
- No runtime integration or changes to weapon/body sweeps and combat contacts.
- No friction, bounce, surface materials, skin offset or depenetration policy.

## Validation

The headless tests cover face contact, rounded corner contact, edge contact, vertex contact, initial penetration, initial tangency, a clear miss, zero displacement, deterministic repeated results and invalid box bounds. Depenetration tests cover a single face, a two-wall corner, obstacle-order independence, already-separated geometry, explicit failure for an opposing-obstacle configuration and argument validation. Movement-response tests cover first-contact travel, tangential projection, motion away from the surface, initial-overlap inward-motion rejection and null validation. Contact-manifold and movement-solver tests cover simultaneous two-plane corners, sequential obstacle contacts, tangent/separating motion, explicit initial-penetration reporting, bounded iteration and argument validation.

## Acceptance caveat

The time of impact is an estimate to the precision of bounded decimal minimization and bisection, not a symbolic closed-form result. The multi-obstacle solver remains a narrow-phase building block, not a complete character controller. Depenetration and broad-phase world queries must be designed and validated separately before runtime integration.
