# Desvío perfecto — documento histórico sustituido

> **Estado: obsoleto como especificación normativa.** Este documento describía un perfil configurable de desvío perfecto con mitigación de daño y bonificaciones de reducción de Postura. Ese modelo no corresponde a la decisión funcional vigente de Mythical Exodus y no debe utilizarse para implementar el combate.

La mecánica vigente se denomina **bloqueo perfecto** y está definida por `COMBAT-002` en [combat-design-decisions.md](combat-design-decisions.md). El bloqueo perfecto y el desvío perfecto son nombres históricos de la misma respuesta, no dos acciones distintas.

La implementación vigente de la rama de coordinación utiliza:

- `CombatImpactResolutionCoordinator`: punto único que valida la respuesta, coordina la resolución y aplica sus consecuencias una sola vez.
- `ImpactResonanceCalculator`: cálculo puro del potencial de colisión, reparto y respuesta estructural.
- Contratos/consumidores tipados para entregar los estados resultantes al propietario autoritativo.

Distribución funcional:

| Quién bloquea perfectamente | Defensor | Atacante |
|---|---:|---:|
| Jugador | 10 % | 90 % |
| Enemigo | 10 % | 90 % descartado |

Solo se permite contra tajos y estocadas, con cualquier arma, dentro de la ventana temporal confirmada por el sistema de acciones. Barridos, agarres y ataques de área no admiten esta respuesta. La capacidad técnica del defensor no modifica el reparto.

La unidad temporal y la amplitud de la ventana no se fijan en este documento. La detección de hitboxes y la validación geométrica siguen perteneciendo a la integración física y al sistema de acciones.

Este archivo se conserva únicamente para que los enlaces históricos no pierdan contexto. No constituye una fuente de reglas vigente.