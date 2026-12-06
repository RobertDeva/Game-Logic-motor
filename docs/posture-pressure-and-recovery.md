# Presión y recuperación de Postura — Mythical Exodus

**Estado:** conversión directa Vitalidad→Postura y calculadora de Resonancia del Impacto implementadas como servicios puros del dominio, con pruebas unitarias añadidas. Integración con el pipeline de acciones, persistencia de Deuda en el estado del combatiente, orquestación temporal y calibración completa siguen pendientes.  
**Especificación rectora de presión por bloqueo:** [Modelo de Resonancia del Impacto y Deuda de Impacto](posture-impact-resonance-model.md).

## 1. Autoridad del cálculo de presión

La fórmula genérica anterior:

\[
Q=(Q_{base}+Q_{escala})M_{ataque}M_{respuesta}M_{afinidad}
\]

queda **obsoleta para resolver presión procedente de bloqueos**. No debe utilizarse como fórmula final ni ampliarse con nuevos multiplicadores.

La especificación vigente para la siguiente iteración es el [Modelo de Resonancia del Impacto](posture-impact-resonance-model.md), que define:

- Potencial de colisión mediante daño físico potencial, Ruptura derivada y firma del movimiento.
- Absorción estructural mediante Estabilidad postural derivada, equipo, alineación y Deuda de Impacto.
- Distribución específica para bloqueo normal y bloqueos perfectos.
- Deuda de Impacto interna, con acumulación y descarga temporal.
- Separación estricta entre daño físico bloqueable y daño elemental directo a Vitalidad.

La fórmula anterior puede seguir existiendo en el código actual hasta su migración, pero no representa la especificación matemática objetivo. No se debe afirmar que el nuevo modelo esté implementado hasta que se sustituya y se pruebe en el dominio.

## 2. Reglas de daño y Postura

- El bloqueo con armas o escudos solo afecta al componente físico.
- El componente elemental atraviesa el bloqueo y afecta directamente a Vitalidad.
- Todo daño efectivo directo a Vitalidad genera presión proporcional a la fracción de Vitalidad máxima perdida:

\[
P_V=P_{max,obj}\frac{D_{V,efectivo}}{V_{max,obj}}
\]

- El daño físico bloqueado genera presión mediante el Modelo de Resonancia, no mediante la conversión de Vitalidad.
- Un ataque mixto se divide por componentes y cada componente se resuelve una sola vez.
- El daño periódico de veneno, sangrado u otros estados no genera presión automáticamente, salvo regla explícita.
- No existe un límite artificial de presión por impacto. La capacidad máxima de Postura individual continúa siendo un límite del recurso, no de cada golpe.

## 3. Recuperación

Los enemigos recuperan Postura cuando no reciben presión. La recuperación disminuye al bajar su proporción de Vitalidad:

\[
v_{rec}=v_{base}F_{vitalidad}(HP/HP_{max})
\]

La curva de recuperación se configura mediante puntos de interpolación. Exige puntos en los extremos 0 y 1, ratios estrictamente crecientes y multiplicadores no decrecientes con la Vitalidad. Los puntos reales pertenecen al perfil de balance; no se inventan en el código.

La regla funcional confirmada de recuperación automática aplica a enemigos. No se extrapola al jugador sin una decisión funcional expresa.

## 4. Orden temporal

La presión de un impacto debe resolverse antes de cualquier recuperación que corresponda al mismo instante. La recuperación no puede reducir retroactivamente la presión recién recibida.

La Deuda de Impacto se actualiza después de aplicar la presión efectiva al receptor. Su descarga temporal se procesa en intervalos sin nuevo impacto, respetando un orden determinista.

## 5. Implementación y trabajo pendiente

Servicios de dominio añadidos:

- VitalityPostureConversionCalculator: convierte daño efectivo directo a Vitalidad en presión 1:1 por porcentaje de Vitalidad máxima total perdida. No recibe un tipo de daño, por lo que la conversión es idéntica para daño físico y elemental.
- CombatPosturePressureComposer: suma las contribuciones independientes del daño directo que alcanzó Vitalidad y del componente físico bloqueado, evitando que el mismo componente se procese por ambas rutas.
- ImpactResonanceCalculator: calcula potencial de colisión, absorción estructural, distribución de bloqueos y actualización matemática de Deuda de Impacto.
- ImpactResonanceParameters, ImpactRecipientProfile, ImpactResonanceInput e ImpactResonanceResult: contratos inmutables y validados para las entradas y resultados.
- CombatPosturePressureComposer: compone ambos canales sin doble contabilización.
- ImpactResonanceCalculatorTests: pruebas deterministas para referencias, monotonicidad, estabilidad, bloqueos normales/perfectos, descarte del 90 %, Deuda y conversión directa de Vitalidad.

La calculadora no muta CombatantResourceState. Devuelve magnitudes calculadas para que la capa de aplicación coordine la transición inmutable existente. Esta separación es deliberada.

Pendiente para completar la integración:

1. Conectar la calculadora al resolvedor de acciones/ataques sin mezclar el componente elemental con el bloqueo físico.
2. Incorporar Deuda de Impacto al estado temporal del combatiente y coordinar su descarga mediante el reloj lógico.
3. Asegurar que la presión calculada se aplique mediante CombatResourceImpactApplier, sin duplicar la conversión Vitalidad→Postura.
4. Mantener la recuperación postural actual de enemigos y definir su coordinación temporal con la Deuda.
5. Añadir pruebas de integración para ataques físicos, elementales y mixtos, y secuencias de impactos sobre recursos reales.
6. Calibrar referencias y perfiles para jugador, enemigos, élites, jefes y colosos.

La especificación matemática detallada se encuentra en [posture-impact-resonance-model.md](posture-impact-resonance-model.md).
