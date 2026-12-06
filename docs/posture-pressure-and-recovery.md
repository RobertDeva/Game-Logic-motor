# Presión y recuperación de Postura — Mythical Exodus

**Estado:** la recuperación conserva su especificación anterior; el cálculo genérico de presión está sustituido documentalmente por el Modelo de Resonancia del Impacto. La migración del código queda pendiente y no se declara implementada.  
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

## 5. Migración pendiente

La implementación existente de `PosturePressureInput`, `PostureRecoveryCurve`, `PostureRecoveryCalculator` y `PostureRecoveryApplier` debe auditarse antes de modificar contratos.

La migración deberá:

1. Mantener la aplicación inmutable de recursos.
2. Introducir entradas explícitas para daño físico potencial, Ruptura derivada, firma del movimiento, Estabilidad derivada, equipo, guardia y Deuda.
3. Separar el cálculo del potencial de colisión de la distribución y absorción por receptor.
4. Implementar el reparto 10/90 del bloqueo perfecto y el descarte del 90 % cuando lo ejecuta un enemigo.
5. Mantener el daño elemental fuera del bloqueo.
6. Añadir pruebas deterministas de fórmulas, extremos, secuencias y ausencia de doble contabilización.
7. No eliminar la recuperación existente ni alterar su comportamiento confirmado sin una revisión separada.

La especificación matemática detallada y sus pruebas normalizadas se encuentran en [posture-impact-resonance-model.md](posture-impact-resonance-model.md).
