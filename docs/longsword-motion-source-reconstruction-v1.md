# Longsword motion reconstruction — source and authoring contract v1

## Purpose and status

This document establishes the evidence-based reconstruction contract for the 32 actions in `content/weapon-arts/longsword.v1.json`. It does not pretend that medieval treatises contain digital animation curves, metric 3D coordinates, or per-tick sword poses. Historical plates and prose are evidence for guards, lines, tactical relationships, and action sequences; the numeric pose track remains an authored game-animation asset.

The source-backed reconstruction is therefore split into:
1. **Historical evidence** — guard, line, cut family, tactical purpose, and sequence actually described or depicted.
2. **Game reconstruction** — a consistent, explicitly authored 3D execution that preserves that evidence while satisfying the game's collision and timing contracts.
3. **Runtime samples** — exact weapon poses and edge/thrust metadata exported from the approved animation, sampled at 60 Hz and at additional authored sub-tick times where needed.

No runtime pose may be inferred from `rootMotionX/Z`, target sectors, action names, or active windows alone.

## Primary sources and limits

- Fiore dei Liberi, *Fior di Battaglia*, Getty MS Ludwig XV 13, especially the two-handed sword section (folios 22r–32r). The Getty and Morgan manuscript records confirm the two-handed sword section and preserve illustrated plays and explanatory text: https://www.themorgan.org/collection/renaissance-fighting-manual and https://www.getty.edu/art/collection/object/103RK8.
- Fiore Getty manuscript transcription, including descriptions of stepping off-line, crossing and beating opposing swords, and the transition from cover to counterattack: https://the-exiles.com/wp-content/uploads/2022/06/Fiore-Getty-MS-Representation-Combined.pdf
- Johannes Liechtenauer tradition: the five named master cuts and their glosses are useful evidence for cut families, line-taking and counter-actions. The names do not define unique metric trajectories.
- Joachim Meyer, *Gründtliche Beschreibung der Kunst des Fechtens* (1570): later systematic presentation of guards, cuts, footwork and tactical sequences. It is a distinct later tradition and must not be silently conflated with Fiore.
- Jeffrey L. Forgeng, *The Martial Arts of Renaissance Europe*: interpretive secondary source; useful for contextual comparison, not a substitute for manuscript evidence.

The surviving manuals are not modern motion-capture specifications. In particular, Fiore's prose and images do not provide a complete, uniquely determined trajectory for every named technique. Where the source is underdetermined, the game reconstruction must be labelled as adaptation.

## Common authoring coordinate contract

- Units: metres; simulation: 60 logical ticks per second.
- Wielder local axes: +X right, +Y up, +Z forward.
- Weapon local origin: centre of guard; blade extends +Z; grip extends -Z.
- The weapon pose is a right-handed orthonormal basis (right/up/forward).
- The authored asset must include root, pelvis, torso, both hands, guard centre, blade base, blade midpoint, blade tip and active edge direction.
- A cut additionally authors its active edge direction and cutting-plane normal at each sample.
- A thrust additionally authors its point axis and point velocity.
- All authored time values are monotonic and normalized to the action's actual duration. Every active collision window must be covered.
- The exported runtime track contains exact samples; missing samples fail closed. No extrapolation or unapproved angular interpolation is permitted.

## Reconstruction register — all 32 catalog actions

| # | Action | Existing provenance | Historical/game reconstruction basis |
|---:|---|---|---|
| 1 | Oberhau | historical | Descending cut from Vom Tag. Reconstruct a continuous descending diagonal/vertical line; side and final target depend on the authored starting side and body turn. |
| 2 | Unterhau | historical | Ascending cut from a low/lateral guard. Reconstruct an ascending diagonal line; do not mirror Oberhau mechanically. |
| 3 | Zornhau | adapted | Liechtenauer master-cut family. Diagonal entry that takes the opposing line while retaining point threat; the game version must explicitly author whether the action continues as cut or point threat. |
| 4 | Krumphau | adapted | Oblique/curved line-taking action. The weapon must travel around the opposing line; it cannot tunnel through a solid guard. |
| 5 | Zwerchhau | adapted | Transverse cut with high-line coverage. Author the horizontal edge orientation and the turn of the hands/torso; do not treat it as a flat translation. |
| 6 | Schielhau | adapted | Compact oblique action with point alignment. Author both the edge path and the point axis; the name alone does not determine either. |
| 7 | Scheitelhau | adapted | Descending central-line cut. Author the vertical/near-vertical edge path and the actual overhead starting guard. |
| 8 | Estocada directa | adapted | Direct point projection from Pflug/Ochs. Point axis must remain aligned through the active interval; blade collision is not a substitute for point collision. |
| 9 | Estocada baja | adapted | Low-line point projection. Author point axis, body level change and own-leg/ground clearance. |
| 10 | Corte horizontal | historical | Transverse cut. Author a level-specific arc; target height is fixed before commitment. |
| 11 | Corte inverso | adapted | Follow-on cut from a completed prior arc. It must preserve the catalog's free-blade and >=70% first-arc preconditions; no instantaneous reversal. |
| 12 | Corte corto desde contacto | adapted | Short-range action from crossed blades/close bind. Author a compact edge path with guard-to-contact reach <=0.55 m. |
| 13 | Versetzen | adapted | Active interception/deflection. Author the actual crossing point, edge/flat orientation and blade section; result depends on strong/weak contact. |
| 14 | Absetzen | adapted | Interception followed by a point threat. Keep the existing 42–55% interception and 56–66% point-threat windows distinct and author the transition. |
| 15 | Bloqueo ordinario | original | Game-authored defensive cover. Must cover only the declared incoming sector and preserve the 65% vitality-damage reduction contract. |
| 16 | Bloqueo perfecto | original | Game-authored timed cover. Its pose is not itself proof of a perfect block; the existing input/timing interpreter remains authoritative. |
| 17 | Winden | adapted | Persistent blade contact and hilt rotation limited to +/-35 degrees. Author a contact-preserving path and the actual line/point threat. |
| 18 | Hängen | adapted | Hanging guard/contact. Maintain contact only while separation remains <=0.35 m and the opponent does not change line. |
| 19 | Durchwechseln | adapted | Change under/around opposition. Author a continuous path that clears the opposing blade; interception remains possible if the opponent tracks the point. |
| 20 | Zucken | adapted | Withdrawal from contact and re-establishment of threat. The line is uncovered for the catalogued ~120 ms; no hitbox before the blade clears. |
| 21 | Händedrücken | adapted | Close-range hand/weapon pressure. Author the short control path within <=0.65 m; do not treat it as a long-range sword cut. |
| 22 | Durchlaufen | adapted | Close entry along the less exposed side. Author footwork/root path and weapon safety path; never pass through opponent collision volume. |
| 23 | Golpe de pomo | adapted | Compact pommel strike at <=0.55 m. Use pommel geometry only; no blade hitbox substitution. |
| 24 | Empuje/desequilibrio | adapted | Close-range push/off-balance. Author contact point, body alignment and displacement in the specified 0.15–0.45 m range. |
| 25 | Control de arma/brazo | adapted | Close control for <=450 ms. Author the hand/arm control and weapon path; target may resist, turn or break contact. |
| 26 | Línea Dominante | original | Game-authored compact Zornhau-derived action. Preserve its conditional interception-versus-cut outcome and partial coverage. |
| 27 | Respuesta del Trueno | original | Game-authored response after confirmed perfect block. Author its response path; retain the <=650 ms and opponent-commitment preconditions. |
| 28 | Cruz del Horizonte | original | Two separately authored active arcs at 0.30–0.46 and 0.70–0.84. The second requires free blade and target in range. |
| 29 | Punta Errante | original | Feint has no hitbox; author the final point projection separately and activate it only when the corridor is clear. |
| 30 | Dominio del Contacto | original | Contact-pressure evaluation followed by a conditional final thrust or short cut. Author both possible exits; only the selected valid path becomes active. |
| 31 | Retirada de la Hoja | original | Break contact and change angle. Author the withdrawal and exit path; follow-up threat is not automatic. |
| 32 | Corte de la Apertura | original | Select short cut or thrust by distance. Author both branches and preserve the 1.15 opening multiplier only for the valid branch. |

## Export and validation gates

A movement is not spatially certified until its asset supplies:
- complete exact-tick poses from tick 0 through its final tick;
- sub-tick poses where angular travel would otherwise exceed the collision sampling bound;
- edge vector and cutting-plane normal for every cut sample;
- point axis for every thrust sample;
- source/reconstruction provenance, author and asset version;
- continuity, orthonormality, temporal coverage and active-window validation results.

The 32 actions can be researched and reconstructed as a coherent martial corpus, but numeric pose tracks must be exported from the approved animation authoring process. This document deliberately does not fabricate them.
