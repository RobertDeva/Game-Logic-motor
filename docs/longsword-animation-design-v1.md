# Longsword animation design v1 — 32 authored motion tracks

## Decision

The 32-movement longsword art receives an explicit, deterministic, 60 Hz motion track asset. Every movement has a sample for every logical tick from tick 0 through its rounded duration tick. The asset is `content/weapon-arts/longsword.motion.v1.json`.

This closes the **animation design and authored trajectory data** for the current longsword catalogue. It does not claim to be human motion capture, final visual animation, or a substitute for engine-side skeletal animation. It is the authoritative headless weapon-pose path used by collision and execution-quality systems.

## What is authored

Each sample contains:
- `tick`: exact logical action tick.
- `origin`: weapon guard-centre position in the wielder's local frame, metres.
- `right`, `up`, `forward`: a right-handed orthonormal weapon basis.
- `edgeDirection`: the authored cutting-edge direction.
- `pointAxis`: the authored thrust axis.
- `phase`: chamber, delivery, active-path, follow-through or recovery.

Each track also records action ID, source provenance, reconstruction class, style archetype, duration in ticks and active windows copied from the normative weapon-art catalogue.

The asset contains 32 tracks and 1,354 exact-tick keyframes. No missing tick is filled by runtime interpolation or extrapolation.

## Coordinate and runtime contract

- Units are metres.
- The simulation frequency is 60 Hz.
- The wielder-local axes are +X right, +Y up and +Z forward.
- The weapon origin is the centre of the guard; the blade extends along local +Z.
- Pose basis vectors are unit length, mutually orthogonal and right-handed.
- The pose origin is transformed by the authoritative combatant snapshot. It is not world-space data.
- The exact sample at the current elapsed action tick is required. Missing sample means no weapon geometry for that tick and the action must fail closed.
- The root-motion profile remains separately authoritative. Weapon local origin describes the weapon relative to the wielder; it must not be added to root motion twice.
- Collision sampling may interpolate geometry between two already-authored tick poses for substeps. It must not invent intermediate angular poses or replace a missing authored tick.

## Movement families and design intent

The paths are authored as distinct technique families, not a single generic swing:
- Descending cuts: Oberhau, Scheitelhau.
- Ascending cuts: Unterhau.
- Diagonal line-taking and oblique cuts: Zornhau, Krumphau, Schielhau, Línea Dominante.
- Transverse cuts: Zwerchhau, Corte horizontal, Cruz del Horizonte.
- Direct and low thrusts: Estocada directa, Estocada baja.
- Reversal/continuation: Corte inverso.
- Short-range contact cut: Corte corto desde contacto.
- Interception/cover: Versetzen, Absetzen, Bloqueo ordinario, Bloqueo perfecto.
- Contact manipulation: Winden, Hängen, Durchwechseln, Zucken, Händedrücken, Control de arma/brazo, Dominio del Contacto.
- Close-range movement and impact: Durchlaufen, Golpe de pomo, Empuje/desequilibrio.
- Contextual and special branches: Respuesta del Trueno, Punta Errante, Retirada de la Hoja, Corte de la Apertura.

Each movement retains its original catalogue start-state, root-motion, timing, target-sector, damage and posture-pressure rules. This motion asset does not modify those values.

## Branch and conditional actions

The asset defines the weapon path envelope for each named action. Existing action preconditions remain responsible for selecting whether an action may begin. Conditional actions must select the matching authored branch before activation; a branch that has not been authored must not be approximated from another track.

- Absetzen separates interception from the later point threat.
- Cruz del Horizonte preserves two distinct active windows; each is validated independently.
- Punta Errante keeps the feint path non-damaging; only the terminal point path may be active.
- Dominio del Contacto and Corte de la Apertura retain their contextual outcome selection. The caller must select the matching cut/thrust path before the active interval.
- Corte inverso requires the original first-arc completion and free-blade conditions.
- Contact-control actions require real contact and close-range state; their tracks do not manufacture a bind.

The current asset is one canonical path per action. If runtime branching requires geometrically different exits, add separately named branch tracks in a later schema revision rather than mutating one path according to hidden runtime guesses.

## Historical fidelity and attribution

Fiore dei Liberi, the Liechtenauer tradition and Joachim Meyer provide evidence for guards, lines, cut families, tactical relationships and contact actions. They do not provide modern metric coordinates or 60 Hz motion-capture curves.

Accordingly:
- `sourceProvenance` preserves whether the movement was classified as historical, adapted or original in the weapon-art catalogue.
- `reconstruction` explicitly marks these numeric trajectories as authored game adaptations.
- The data is a deliberate, internally consistent playable reconstruction, not a claim that a manuscript directly depicts these exact coordinates.
- Historical movement families are not silently merged into one historical school.

## Acceptance checks

The asset is acceptable as a complete animation-design deliverable when:
1. All 32 catalogue action IDs appear exactly once.
2. Every track has ticks 0 through durationTicks inclusive.
3. Every keyframe contains finite numeric vectors.
4. Each basis is unit length, orthogonal and right-handed within 0.0001.
5. The edge direction and point axis are unit vectors.
6. The action duration and active windows match the catalogue.
7. No track consumes stamina or alters combat damage, posture, cancellation, block, dodge, jump or COMBAT-002 rules.
8. The runtime adapter uses exact elapsed ticks and fails closed on absent samples.

## Remaining engineering integration

The motion design and baked pose data are complete. The remaining engineering work is to add a strict JSON loader that validates this schema, constructs `CombatWeaponPoseTrack` instances, verifies the action IDs against the catalogue and supplies the edge/point vectors to the execution-quality validator. Then run the complete test suite and wire the loader into the headless runtime.

No animation engine, Animator, GameObject or renderer dependency may enter Domain or Application.
