# Movimiento espacial autoritativo v1.0

**Estado:** implementado como fundamento técnico en PR #47; pendiente de integración en `main`.
**Runtime:** `HeadlessCombatRuntime` — reloj lógico compartido (60 ticks/s como configuración de Mythical Exodus).

## 1. Objetivo y autoridad

La posición y el movimiento de cada combatiente pertenecen al runtime lógico. Un cliente gráfico podrá interpolar y presentar estos valores, pero no decide la posición autoritativa ni el resultado de las reglas. La simulación no depende de animaciones, física de Unity/Unreal/Godot, reloj de pared ni aritmética de coma flotante binaria.

## 2. Estado espacial

`CombatantSpatialState` conserva:
- identidad del combatiente;
- posición tridimensional `CombatVector3` (X/Z plano horizontal; Y vertical);
- orientación planar `CombatFacing`, expresada como vector unitario X/Z;
- velocidad como desplazamiento por tick lógico.

Los vectores utilizan `decimal`. La orientación se representa con componentes normalizados en lugar de ángulos y funciones trigonométricas, evitando diferencias de implementación entre plataformas. La orientación inicial del registro headless es +Z. El estado es inmutable: los cambios producen nuevos snapshots.

## 3. Movimiento raíz

`CombatRootMotionProfile` contiene keyframes ordenados por tick con desplazamiento local acumulativo. El primer keyframe debe ser tick 0 con desplazamiento cero; los ticks posteriores deben crecer estrictamente. Entre muestras se utiliza interpolación lineal decimal.

El delta aplicado en un tick es:

`delta(t) = cumulative(t) - cumulative(t - 1)`

El desplazamiento local se interpreta como X lateral, Y vertical y Z hacia delante. Se transforma al mundo usando el vector Forward y su perpendicular Right derivados de `CombatFacing`. El resultado actualiza posición y velocidad por tick.

`CombatActionTimelineDefinition` puede incluir un perfil opcional. Su duración no puede exceder la duración de movimiento de la acción; no se infieren curvas para artes o técnicas que todavía no tienen contenido explícito.

## 4. Integración temporal

`HeadlessCombatRuntime` avanza la simulación espacial en pasos de un tick, aunque una operación solicite avanzar varios ticks. En cada iteración:
1. obtiene las acciones activas del tick anterior;
2. calcula y aplica el delta root motion de ese tick;
3. avanza el scheduler al nuevo tick.

Este orden aplica el último desplazamiento antes de que el scheduler retire una acción que acaba de completar. La simulación espacial y el scheduler mantienen el mismo tick lógico.

## 5. Concurrencia de movimiento raíz

No existe todavía una política aprobada de mezcla para dos perfiles root motion simultáneos en un combatiente. Por ello, si una nueva acción con root motion podría coexistir con otra que ya mueve mediante root motion, el scheduler la deja en cola. Una futura política de mezcla debe especificar composición, prioridades, cancelación y conservación de desplazamiento antes de permitir esa concurrencia.

## 6. Límites actuales

- No implementa locomoción libre basada en input ni aceleración/frenado.
- No implementa colisiones, geometría, navegación, suelo, gravedad, hitboxes, consultas barridas ni generación de candidatos de impacto.
- No implementa movimiento espacial de Dodge/Jump, i-frames ni el empuje COMBAT-006.
- No implementa root motion de todas las técnicas: el perfil es una capacidad de contenido, no una curva inventada para cada movimiento.
- El estado espacial es runtime y no se incluye todavía en el documento de guardado JSON.
- El registro inicial del runtime coloca al combatiente en (0,0,0), mirando +Z; los adaptadores pueden establecer un estado espacial explícito.

## 7. Pruebas

La suite cubre:
- transformación del desplazamiento local según orientación;
- avance exacto tick a tick y actualización de posición/velocidad;
- rechazo de keyframes no monótonos y saltos de ticks;
- conexión del reloj headless con el perfil root motion;
- cola de una segunda acción root motion ante ausencia de política de mezcla.

La CI de PR #47 completó build y 472/472 pruebas tras corregir una expectativa de prueba sobre la velocidad al finalizar el movimiento. No se afirma validación de geometría ni de combate jugable completo.
