# Sistema integrado de defensa, presión y recuperación de Postura

**Proyecto:** Mythical Exodus  
**Estado:** el flujo central de impactos de ataques normales, Artes de Combate y ataques enemigos está integrado en `CombatImpactResolutionCoordinator`. La coordinación temporal de recuperación de Postura y descarga de Deuda está implementada en `CombatTemporalCoordinator`; `JsonCombatTemporalStateStore` aporta persistencia durable y `CombatSimulationStepCoordinator` establece el orden del paso lógico. La composición del host ejecutable, el ciclo de vida de estados temporales y la validación/calibración amplia siguen pendientes; las interacciones físicas ambientales de COMBAT-008 también quedan fuera de ese flujo.  
**Autoridad:** las reglas de recuperación recuperadas del ZIP prevalecen sobre la antigua curva configurable del código. El modelo defensivo posterior se conserva como una capa separada que alimenta la presión postural.

## 1. Separación de responsabilidades

El sistema se compone de dos subsistemas que cooperan, pero no deben confundirse:

### A. Respuesta defensiva de la entidad

Resuelve qué sucede cuando un ataque alcanza a una entidad. Incluye:

- Descomposición del ataque en componentes físicos y elementales.
- Defensa, absorción y resistencias aplicables a cada componente.
- Bloqueo físico con arma o escudo.
- Bloqueo perfecto/desvío.
- Estabilidad postural del receptor.
- Resonancia del Impacto y Deuda de Impacto.
- Daño efectivo que llega a Vitalidad y presión postural generada por el impacto.

La Estabilidad postural pertenece a esta capa: modifica la respuesta estructural del receptor frente a un impacto. No determina cuánto se recupera por segundo.

### B. Recuperación temporal de Postura

Resuelve cuánto disminuye la Postura acumulada con el paso del tiempo. Incluye:

- Tasa base de recuperación, mejorable mediante atributos.
- Recuperación normal cuando no se recibe presión.
- Recuperación reducida mientras se recibe presión.
- Penalización progresiva según la Vitalidad total restante.
- Aplicación continua y proporcional al tiempo transcurrido.

La recuperación es un comportamiento temporal del recurso, no una defensa frente al golpe.

## 2. Reglas aprobadas de recuperación

Los valores base son porcentajes de la **Postura máxima de la entidad por segundo**, no porcentajes de la Postura actualmente acumulada.

| Estado | Tasa base | Tasa con mejora máxima de atributos |
|---|---:|---:|
| Sin recibir presión | 5 %/s | 8 %/s |
| Recibiendo presión | 10 % de la tasa normal | 0,5–0,8 %/s |

- La tasa normal comienza en 5 % por segundo.
- Mejorar las estadísticas correspondientes puede elevarla progresivamente hasta 8 % por segundo.
- Vitalidad es la influencia principal en Recuperación de Postura.
- Agilidad es la influencia secundaria.
- La contribución exacta de cada atributo a la progresión entre 5 % y 8 % se debe tomar de la política central de estadísticas derivadas; no se inventa aquí una proporción ni una curva adicional.
- Mientras la entidad recibe presión, la recuperación no se detiene: utiliza el 10 % de su propia tasa normal derivada. Por tanto, la tasa bajo presión varía entre 0,5 % y 0,8 % de Postura máxima por segundo según sus atributos. La penalización por Vitalidad se aplica también a esta tasa.
- La regla se aplica tanto al jugador como a los enemigos.
- La recuperación no restaura Vitalidad ni Aura, Maná o Prana.

### 2.1 Penalización por Vitalidad

Sea:

- (V): Vitalidad total actual dividida entre la Vitalidad total máxima, en el intervalo [0, 1].
- (M(V)): multiplicador de recuperación por Vitalidad.

La curva aprobada es:

\[
M(V)=
\begin{cases}
1 & V\geq 0.80\\
0.9^{\frac{0.80-V}{0.05}} & 0\leq V<0.80
\end{cases}
\]

Interpretación:

- Con Vitalidad igual o superior al 80 %, no existe penalización.
- Por cada descenso de 5 puntos porcentuales por debajo del 80 %, la velocidad de recuperación que quedaba se reduce otro 10 %.
- La reducción es compuesta, no aditiva.
- La función se evalúa continuamente entre umbrales; no se aplican escalones discretos.
- En entidades con varias barras de Vitalidad, (V) utiliza la Vitalidad restante de todas las barras frente a la Vitalidad máxima total, no solo la barra activa.

Ejemplos del multiplicador:

| Vitalidad total restante | Multiplicador |
|---:|---:|
| 100 % | 100 % |
| 80 % | 100 % |
| 75 % | 90 % |
| 70 % | 81 % |
| 60 % | 65,61 % |
| 0 % | 18,53 % aproximadamente |

### 2.2 Fórmula temporal completa

Sea:

- (P_{max}): Postura máxima.
- (r_b): tasa base derivada de atributos, entre 0,05 y 0,08 por segundo.
- (r_p): tasa bajo presión, igual a 0,10 × r_b; conserva proporcionalmente las mejoras de la tasa normal.
- (Delta t): tiempo transcurrido en segundos.
- (M(V)): multiplicador de Vitalidad.

\[
\boxed{\Delta P_{rec}=P_{max}\cdot M(V)\cdot\Delta t\cdot\begin{cases}r_b & \text{sin presión}\\0.10r_b & \text{bajo presión}\end{cases}}
\]

La tasa efectiva por segundo es:

\[
r_{efectiva}=\begin{cases}r_b\cdot M(V) & \text{sin presión}\\0.10r_b\cdot M(V) & \text{bajo presión}\end{cases}
\]

Ejemplo con Postura máxima de 200, tasa base del 5 % y Vitalidad del 100 %:

- Sin presión: 10 puntos por segundo.
- Bajo presión: 1 punto por segundo (10 % de la tasa normal del 5 %).
- Medio segundo sin presión: 5 puntos.
- Medio segundo bajo presión: 0,5 puntos (10 % de la tasa normal × 200 puntos), antes de penalización por Vitalidad.

La recuperación es continua: los intervalos menores de un segundo producen su fracción correspondiente y al completar un segundo alcanzan la cantidad definida por la tasa.

## 3. Resolución defensiva del impacto

### 3.1 Separación de componentes

Cada ataque se descompone en sus componentes físicos y elementales antes de resolver la defensa:

- El bloqueo con armas o escudos solo afecta al componente físico.
- El componente elemental atraviesa el bloqueo y se resuelve directamente contra Vitalidad.
- Las defensas, absorciones y resistencias se aplican según el tipo de daño y el perfil del receptor.

No se puede enviar el mismo componente simultáneamente por la ruta de bloqueo y por la ruta de daño directo.

### 3.2 Daño directo a Vitalidad → presión postural

Todo daño directo efectivo que alcanza Vitalidad genera presión proporcional a la fracción de Vitalidad máxima total perdida:

\[
\boxed{P_V=P_{max,obj}\frac{D_{V,efectivo}}{V_{max,obj}}}
\]

La conversión no depende de si el daño directo es físico o elemental. El daño periódico de veneno, sangrado u otros estados queda excluido por defecto, salvo regla expresa.

### 3.3 Componente físico bloqueado → Resonancia del Impacto

El componente físico bloqueado no usa la conversión de Vitalidad. Utiliza el Modelo de Resonancia del Impacto:

1. Se calcula un potencial de colisión a partir del daño físico potencial, Ruptura derivada del atacante y firma del movimiento.
2. Se determina la asignación según bloqueo normal o perfecto.
3. Cada receptor aplica su propia respuesta estructural según Estabilidad postural derivada, equipo, alineación y Deuda de Impacto.
4. El resultado es la presión postural efectiva recibida por cada entidad.

La Deuda de Impacto es memoria estructural interna. No es Postura, no es una barra visible y no sustituye la recuperación de Postura. Se acumula al recibir presión efectiva y se descarga mediante su propio proceso temporal.

### 3.4 Distribución de bloqueo perfecto

La asignación se hace sobre un único potencial de colisión, antes de la respuesta estructural individual:

| Respuesta | Defensor | Atacante |
|---|---:|---:|
| Bloqueo normal | 100 % | 0 % |
| Perfecto del jugador | 10 % | 90 % |
| Perfecto del enemigo | 10 % | 0 %; el 90 % restante se descarta |

Cada receptor que recibe una fracción aplica su propia Estabilidad, equipo y Deuda. Por ello, la presión final aplicada no tiene por qué mantener una relación aritmética 10:90 si los perfiles estructurales son distintos.

## 4. Composición de presión sin doble contabilización

La presión de una entidad en un evento puede recibir contribuciones independientes:

\[
P_{total,obj}=P_{Vitalidad,directa}+P_{físico,bloqueado}
\]

Reglas:

- (P_{Vitalidad,directa}) solo incluye daño efectivo que llegó a Vitalidad.
- (P_{físico,bloqueado}) solo incluye presión calculada por Resonancia del Impacto y asignada a esa entidad.
- El componente físico bloqueado no se vuelve a incluir como daño directo a Vitalidad.
- El componente elemental que atravesó el bloqueo no se introduce en Resonancia del Impacto.
- En un bloqueo perfecto del jugador, la presión asignada al atacante se compone y aplica al atacante como una contribución independiente.
- En un bloqueo perfecto enemigo, el 90 % descartado no se convierte en presión, daño ni Deuda de Impacto para el jugador.

`CombatImpactResolutionCoordinator` utiliza `CombatPosturePressureComposer` para combinar los dos canales independientes que pueden alcanzar a una entidad: conversión de daño directo efectivo a Vitalidad y presión física bloqueada por Resonancia. Cada componente se procesa una sola vez.

## 5. Orden determinista del evento de combate

Para cada impacto:

1. Construir el ataque y separar sus componentes físicos y elementales.
2. Resolver la defensa y mitigación de cada componente.
3. Resolver el bloqueo físico normal o perfecto, si corresponde.
4. Calcular la presión de Resonancia del componente físico bloqueado y distribuirla.
5. Calcular el daño directo efectivo que alcanzó Vitalidad.
6. Convertir ese daño directo a presión postural proporcional.
7. Componer, por entidad receptora, las contribuciones de presión independientes.
8. Aplicar daño a Vitalidad y presión a Postura mediante la transición inmutable de recursos.
9. Actualizar la Deuda de Impacto de los receptores que recibieron presión efectiva.
10. Evaluar las condiciones de ruptura de Postura, agotamiento de Vitalidad y disponibilidad de Muertebendita.
11. Procesar la recuperación temporal de Postura para el intervalo lógico, utilizando el estado de Vitalidad resultante y el indicador de presión recibida.
12. Procesar la descarga temporal de Deuda de Impacto mediante su propio reloj, sin confundirla con la recuperación de Postura.

La recuperación nunca debe ejecutarse antes de aplicar la presión del impacto que pertenece al mismo instante lógico. Un impacto nuevo no puede ser reducido retroactivamente por una recuperación que todavía no correspondía.

## 6. Relación entre Estabilidad, ruptura y recuperación

| Concepto | Función | Capa |
|---|---|---|
| Estabilidad postural | Reduce o modula la presión estructural recibida por impacto | Defensa |
| Resistencia a la ruptura de Postura | Interviene en la resistencia del recurso a alcanzar su condición de ruptura, según su política específica | Defensa/umbral |
| Postura máxima | Define la capacidad total del recurso | Estadística derivada |
| Recuperación de Postura | Determina cuánto recurso se restaura por unidad de tiempo | Sistema temporal |
| Deuda de Impacto | Conserva memoria estructural de impactos recientes y modifica la absorción posterior | Estado temporal defensivo |

No se deben fusionar Estabilidad y Recuperación en una sola estadística. Vitalidad influye principalmente en ambas, pero sus efectos matemáticos y momentos de aplicación son distintos.

## 7. Ruptura y Muertebendita

La Postura acumulada es un recurso independiente de Vitalidad.

- Al alcanzar el umbral de ruptura, la entidad queda expuesta a Muertebendita; no se ejecuta automáticamente al jugador.
- El agotamiento de Vitalidad también puede habilitar Muertebendita, como condición independiente de la ruptura de Postura.
- Los enemigos resistentes pueden tener varias barras de Vitalidad y una sola barra de Postura. Cada ejecución consume la barra de Vitalidad actual y reinicia la Postura para la siguiente vida; la ejecución final los derrota.
- La recuperación de Postura no debe cancelar ni revertir una ventana de ejecución ya concedida. Las reglas de duración y cierre de esa ventana pertenecen al resolvedor de ejecución.

## 8. Límites de implementación y tareas pendientes

Ya existen calculadoras puras para:

- Resonancia del Impacto y Deuda de Impacto.
- Conversión de daño directo a Vitalidad en presión postural.
- Composición de presión por canales independientes.
- Aplicación inmutable del impacto sobre Vitalidad y Postura.
- Cálculo y aplicación de recuperación de Postura.

La tasa entre 5 % y 8 % debe llegar a la calculadora después de aplicar la política central de estadísticas derivadas. La relación cualitativa aprobada es Vitalidad principal y Agilidad secundaria; los coeficientes exactos de esa derivación no se inventan en este documento.

Queda pendiente:

1. Componer `JsonCombatTemporalStateStore` en el host, registrar cada combatiente activo y pasar la misma instancia como `stateSink` a `CombatImpactConsumerRegistration.Register`.
2. Conectar el ciclo de combate a `CombatSimulationStepCoordinator.ProcessCurrentInstant`, resolviendo el lote completo antes del pase temporal y usando `RetryTemporalPhase` sin repetir impactos cuando haya conflictos.
3. Definir la gestión del ciclo de vida de estados al terminar encuentros, retirar combatientes o descargar zonas.
4. Ampliar las pruebas de integración a perfiles y casos límite: jugador, enemigos, élites, jefes y colosos, secuencias de impactos y cambios de Vitalidad.
5. Calibrar perfiles mediante simulaciones y pruebas jugables.

**Criterio de cierre:** la integración de impactos se considera cubierta por el coordinador central cuando cada componente se resuelve una sola vez y se aplica al estado correcto. El subsistema temporal se cerrará cuando el reloj lógico ejecute recuperación normal (5–8 %/s), recuperación bajo presión (10 % de la tasa normal individual), la curva continua de Vitalidad y descarga de Deuda de Impacto, sin duplicaciones ni contradicciones.
