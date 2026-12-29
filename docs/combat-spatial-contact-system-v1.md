# Combat spatial contact system v1

## Purpose

The spatial system determines what physically contacted what after a movement has executed. Martial-art definitions describe execution intent and constraints; they do not preselect weapon surfaces or defender body zones.

The authoritative sequence is:

1. Resolve the scheduled action and its active window.
2. Read exact authored weapon poses and combatant spatial snapshots.
3. Run conservative broad-phase filtering where available.
4. Run narrow-phase shape intersection, including the swept interval between exact tick samples.
5. Resolve named weapon parts and named defender body zones.
6. Calculate a geometric contact manifold.
7. Validate the movement's physical execution independently of contact localization.
8. Pass the contact evidence and validated execution multiplier to central impact resolution.

## Authored body-zone maps

CombatBodyCollisionMap contains stable zone identifiers and local-space sphere/capsule shapes. The map is attached to CombatantDefinition, can be loaded from version-1 combatant JSON, and is transformed using the combatant's authoritative position and facing.

Supported JSON zone forms:

- shape: "sphere" requires radius, centerX, centerY, and centerZ.
- shape: "capsule" requires radius, startX, startY, startZ, endX, endY, and endZ.

Zone identifiers must be unique within a combatant map. Geometry is content-authored: no anatomical dimensions, default zones, or missing coordinates are inferred. An absent body map preserves the legacy unnamed-profile path; a present map is used by the headless weapon-contact runtime.

## Broad and narrow phase

CombatSpatialMap returns conservative candidate pairs using bounding spheres around authored body zones and exposes a shape-level broad-phase query. Capsule bounds use a decimal L1 upper bound, so the broad phase may return false positives but does not intentionally discard a possible overlap. The shape-level query is now applied before narrow-phase tests in named-body, legacy weapon, generic geometry, and weapon-to-weapon contact detectors. It never confirms contact.

CombatGeometryQuery remains the narrow-phase authority. CombatNamedBodyContactDetector supports both current-pose and swept-tick contacts. Swept evaluation uses exact authored endpoint poses and the configured deterministic substeps. It does not invent intermediate angular poses.

The entity-level broad phase uses deterministic sweep-and-prune over conservative world-space AABBs, then confirms candidate pairs against the authored zone bounding spheres. This avoids testing every entity pair in sparse encounters while retaining conservative results; worst-case dense overlap remains quadratic. Shape-level broad-phase filtering is also applied before narrow-phase intersections. Production encounter profiling is still required before choosing a grid or hierarchical index.

## Contact manifold and kinematics

For sphere/capsule pairs, CombatContactManifoldCalculator returns:

- contact point,
- normal from the first shape toward the second (nullable when coincident centerlines make it geometrically undefined),
- penetration depth,
- centerline distance,
- measured non-overlap surface separation,
- normalized time fraction of first contact within the swept tick.

CombatNamedBodyContactDetector derives the same material point on the weapon and body zone from the manifold's segment parameters, transforms those local points through the exact previous/current poses and spatial snapshots, and computes their relative velocity in metres per second. This captures actor translation and authored weapon/body rotation between the exact samples. CombatContactKinematicsCalculator then projects that relative velocity onto the contact normal to calculate closing speed. Both values are carried into CombatImpactContact. No actor-center velocity is substituted for rotational point velocity.

## Contact rearming

CombatContactRearmTracker is independent of the damage ledger. A continuous overlap is one contact. It rearms only after the measured surface gap reaches the normative 0.08 m threshold. The damage ledger continues to enforce one resolved damage impact per target and action instance; rearming does not silently override that separate invariant.

## Cut and thrust execution quality

CombatWeaponExecutionQualityValidator is independent of collision detection:

- Cut: active-edge orientation within ±65° of the authored cut-plane orientation; relative blade speed at least 2.0 m/s. Valid speeds below 3.0 m/s use multiplier 0.65; at or above 3.0 m/s use 1.0.
- Thrust: thrust-axis alignment within ±18° of the authored intended axis; relative tip speed at least 1.5 m/s.

Angular comparisons use decimal dot-product bounds, not runtime trigonometry. Missing/zero orientation vectors fail closed. The validated multiplier is carried by CombatImpactResolutionRequest and applied by the central coordinator before affinity and defensive mitigation.

The validator can consume the relative point velocity calculated by the contact system, so the speed test is based on the actual interacting weapon/body points rather than actor-center motion. Orientation vectors remain explicitly authored inputs. The runtime does not yet derive those orientation vectors from every movement's authored edge/cut-plane/thrust-axis metadata. The movement catalog also still needs authored per-tick trajectories and active-edge/cut-plane or thrust-axis metadata before every longsword movement can be certified. No fallback vectors or guessed speeds are allowed.

## Weapon-to-weapon contact

CombatWeaponToWeaponContactDetector evaluates the complete geometries of both weapons over exact previous/current poses. It returns the actual contacting parts, contact manifold, relative point kinematics, and normalized first-contact time within the tick. When the contacting part is the blade capsule, its manifold segment parameter classifies the contact along the blade: strong 0–35% from the guard, middle 35–70%, and weak 70–100%. These are contact-location categories only; no force, damage, or automatic-deflection multiplier is invented. The detector is currently a geometry-evidence service, not a runtime clash resolver. The first-contact time fraction is retained so a future resolver can compare clash timing with body-contact timing. Force transfer, deflection, blade binding, and whether a clash interrupts an attack remain deliberately unspecified until those combat rules are approved.

## Contact data in impact results

For named body maps, the headless runtime passes every actual swept contact's weapon-part ID, defender-zone ID, point, normal, and penetration depth into the impact request. The central resolver preserves that evidence, including normalized contact time and point kinematics, in CombatImpactResolutionResult. Zone-specific damage, armor, or vulnerability multipliers are intentionally not invented; those require separately approved combat rules and content.

## Explicit remaining work before phase 3 can be certified complete

1. Derive contact-point linear and angular velocities from exact previous/current weapon and body poses; attach those kinematics to impact contact data.
2. Author and validate per-tick weapon pose trajectories and active-edge/cut-plane/thrust-axis data for the longsword movement catalog.
3. Profile sweep-and-prune candidate generation against representative encounter sizes and decide from measurements whether a grid or hierarchical index is warranted.
4. Add end-to-end tests for persistent contact, separation/rearm, multiple simultaneous body zones, moving/rotating defenders, and the approved defense/COMBAT-002 invariants.
5. Verify all authored combatant profiles have appropriate body-zone maps; do not fabricate dimensions for unspecified body types.

These are implementation and content-validation requirements, not reasons to weaken the geometric or execution contracts above.


## Addendum — alcance del barrido (29 December 2026)

The current weapon/body sweep uses deterministic adaptive substeps between sampled endpoint poses. It reports the first sampled intersection, not an analytic earliest time of impact for arbitrary shapes. The current shape set is sphere/capsule; this detector is not a general body-versus-world-obstacle sweep and does not implement movement response or sliding. Rotation between the endpoint samples is not reconstructed by the current sweep.
