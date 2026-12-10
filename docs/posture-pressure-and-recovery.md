# Presión y recuperación de Postura — Mythical Exodus

**Estado:** el flujo de impactos está integrado en `CombatImpactResolutionCoordinator`. La recuperación de Postura y descarga de Deuda están conectadas al reloj lógico mediante `CombatTemporalCoordinator` y `ICombatTemporalStateStore`. `JsonCombatTemporalStateStore` implementa persistencia durable y `CombatSimulationStepCoordinator` establece el orden impactos→tiempo. Falta la composición en el host ejecutable, la gestión del ciclo de vida y la validación/calibración amplia.  
**Documento de integración:** [Sistema integrado de defensa, presión y recuperación de Postura](integrated-defense-posture-system.md).

## 1. Autoridad del cálculo de presión

La fórmula genérica anterior:

\[
Q=(Q_{base}+Q_{escala})M_{ataque}M_{respuesta}M_{afinidad}
\]

queda obsoleta para resolver presión procedente de bloqueos. No debe utilizarse como fórmula final ni ampliarse con nuevos multiplicadores.

La especificación vigente para la presión física bloqueada es el [Modelo de Resonancia del Impacto y Deuda de Impacto](posture-impact-resonance-model.md), que define:

- Potencial de colisión mediante daño físico potencial, Ruptura derivada y firma del movimiento.
- Absorción estructural mediante Estabilidad postural derivada, equipo, alineación y Deuda de Impacto.
- Distribución específica para bloqueo normal y bloqueos perfectos.
- Deuda de Impacto interna, con acumulación y descarga temporal.
- Separación estricta entre daño físico bloqueable y daño elemental directo a Vitalidad.

La fórmula genérica puede seguir existiendo en código legado hasta su migración, pero no representa la especificación matemática objetivo.

## 2. Reglas de daño y presión postural

- El bloqueo con armas o escudos solo afecta al componente físico.
- El componente elemental atraviesa el bloqueo y afecta directamente a Vitalidad.
- Todo daño directo efectivo que alcanza Vitalidad genera presión proporcional a la fracción de Vitalidad máxima total perdida:

\[
P_V=P_{max,obj}\frac{D_{V,efectivo}}{V_{max,obj}}
\]

- El daño físico bloqueado genera presión mediante Resonancia del Impacto, no mediante la conversión de Vitalidad.
- Los ataques mixtos se separan por componente. El físico se bloquea; el elemental llega a Vitalidad. No se duplica un mismo componente en ambos canales.
- El daño periódico de veneno, sangrado u otros estados no genera presión automáticamente, salvo regla explícita.
- No existe un límite artificial de presión por impacto. La capacidad máxima de Postura individual continúa siendo el límite del recurso.

## 3. Recuperación de Postura: regla rectora del ZIP

La antigua curva configurable de recuperación queda sustituida por la regla funcional recuperada del ZIP.

### 3.1 Tasas aprobadas

Las tasas son porcentajes de la Postura máxima por segundo:

| Estado | Base | Con mejora máxima de atributos |
|---|---:|---:|
| Sin presión | 5 %/s | 8 %/s |
| Bajo presión | 10 % de la tasa normal | 0,5–0,8 %/s |

- Vitalidad es la influencia principal en Recuperación de Postura.
- Agilidad es la influencia secundaria.
- El valor base puede mejorar progresivamente desde 5 % hasta 8 % por segundo.
- Mientras se recibe presión, se utiliza el 10 % de la tasa normal individual del combatiente. Por tanto, la tasa bajo presión varía proporcionalmente entre 0,5 %/s y 0,8 %/s según su tasa normal derivada.
- Se aplica a jugador y enemigos.
- La derivación exacta del valor entre 5 % y 8 % pertenece a la política central de estadísticas derivadas; no se fijan coeficientes no aprobados.

### 3.2 Penalización por Vitalidad

Sea (V) la proporción de Vitalidad total restante respecto a la Vitalidad total máxima:

\[
M(V)=
\begin{cases}
1 & V\geq0.80\\
0.9^{\frac{0.80-V}{0.05}} & 0\leq V<0.80
\end{cases}
\]

Por cada descenso de 5 puntos porcentuales por debajo del 80 %, la velocidad restante se reduce otro 10 % de manera compuesta. La función es continua entre umbrales.

En entidades con varias barras, se utiliza la Vitalidad total restante de todas las barras, no solo la barra activa.

### 3.3 Recuperación continua

\[
\boxed{\Delta P_{rec}=P_{max}\cdot M(V)\cdot\Delta t\cdot\begin{cases}r_b & \text{sin presión}\\0.10r_b & \text{bajo presión}\end{cases}}
\]

Donde (r_b) está entre 0,05 y 0,08 para recuperación normal; bajo presión se utiliza el 10 % de ese mismo valor. Ambas tasas se multiplican por (M(V)) y por (Delta t), el tiempo transcurrido en segundos.

La recuperación se calcula proporcionalmente a intervalos fraccionarios. No se aplican saltos discretos una vez por segundo.

## 4. Orden temporal

- La presión de un impacto se resuelve y aplica antes de cualquier recuperación correspondiente al mismo instante lógico.
- La recuperación utiliza el estado de Vitalidad resultante del impacto.
- Recibir presión sustituye la tasa normal por el 10 % de esa misma tasa; no la anula.
- La Deuda de Impacto se actualiza después de aplicar la presión efectiva al receptor.
- La descarga de Deuda de Impacto se procesa mediante un reloj temporal separado y determinista.
- La recuperación de Postura y la descarga de Deuda de Impacto son procesos distintos.

## 5. Implementación

Servicios de dominio existentes:

- `VitalityPostureConversionCalculator`: convierte daño directo efectivo a Vitalidad en presión proporcional a la fracción de Vitalidad máxima total perdida.
- `CombatPosturePressureComposer`: combina la presión derivada del daño efectivo aplicado a Vitalidad con la presión física bloqueada ya calculada por Resonancia.
- `CombatImpactResolutionCoordinator`: invoca el compositor dentro del flujo único de impacto y aplica el resultado una sola vez.
- `ImpactResonanceCalculator`: calcula potencial de colisión, absorción estructural, distribución de bloqueos y actualización matemática de Deuda de Impacto.
- `CombatResourceImpactApplier`: aplica Vitalidad y Postura como una transición inmutable de recursos.
- `PostureRecoveryCalculator`: calcula recuperación continua con tasa normal derivada de 5–8 %/s o el 10 % de esa tasa bajo presión, aplicando la curva aprobada de Vitalidad a ambas.
- `PostureRecoveryApplier`: aplica la recuperación al recurso de Postura respetando sus límites.
- `CombatTemporalCoordinator`: convierte los ticks del reloj lógico a segundos usando la frecuencia suministrada por el host y ejecuta recuperación y descarga de Deuda después de que los impactos del instante se hayan registrado.
- `CombatSimulationStepCoordinator`: ofrece el punto de ordenación del paso; ejecuta el lote completo de impactos y solo después el pase temporal. Permite reintentar únicamente la fase temporal si hay conflictos de revisión.
- `CombatTemporalState`: mantiene juntos recursos, estadísticas de recuperación, Deuda, instante procesado, indicador de presión del intervalo y revisión del estado.
- `ICombatTemporalStateStore`: contrato de estado autoritativo con commits por revisión; `InMemoryCombatTemporalStateStore` es una implementación de referencia en memoria y `JsonCombatTemporalStateStore` conserva el estado mediante persistencia JSON durable por archivo.

## 6. Trabajo pendiente para cerrar la integración temporal y ampliar la validación

1. Componer `JsonCombatTemporalStateStore` en el host de Mythical Exodus, registrar cada combatiente activo y suministrar esa misma instancia como `stateSink` a `CombatImpactConsumerRegistration.Register`.
2. Conectar el ciclo de combate al `CombatSimulationStepCoordinator`: avanzar el reloj, resolver el lote completo del instante mediante `ProcessCurrentInstant` y reintentar solo la fase temporal con `RetryTemporalPhase` si aparecen conflictos.
3. Definir la gestión del ciclo de vida de los estados temporales al terminar encuentros, retirar combatientes o descargar zonas.
4. Ampliar las pruebas de integración a perfiles de jugador, enemigos, élites, jefes y colosos, incluidas secuencias de impactos, cambios de Vitalidad, presión concurrente y reinicio/carga de estado.
5. Calibrar referencias y perfiles mediante simulaciones y pruebas jugables.

La especificación completa de flujo, distribución, ecuaciones y separación de responsabilidades se encuentra en [integrated-defense-posture-system.md](integrated-defense-posture-system.md). El contrato de llamada desde el host está en [combat-temporal-runtime-integration.md](combat-temporal-runtime-integration.md).
