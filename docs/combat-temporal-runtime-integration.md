# Integración temporal del combate — Mythical Exodus

**Estado:** host headless, persistencia temporal, resolución de impactos, outbox y registro autoritativo de combatientes implementados. El scheduler de acciones, el ciclo completo del mundo y la máquina de estados de acciones siguen pendientes.

## 1. Composición real del host

HeadlessCombatRuntime compone JsonCombatTemporalStateStore, ManualGameClock, CalculationCoordinator y sus consumidores, CombatImpactResolutionCoordinator, CombatTemporalCoordinator, CombatSimulationStepCoordinator y CombatantRegistrationService. Todos comparten el mismo almacén temporal y el reloj lógico del host.

El llamador suministra una frecuencia positiva de ticks por segundo. El runtime no consulta el reloj de pared para reglas de juego.

## 2. Checkpoint y versiones de esquema

El checkpoint global de tiempo lógico (CurrentTick y TicksPerSecond) se incorporó en la evolución histórica del esquema temporal v5. Esa referencia describe la versión en que apareció el checkpoint, no la versión activa del documento compartido.

El documento compartido actual de JsonCombatTemporalStateStore es el **esquema v8**. Incluye el checkpoint temporal junto con combatientes, impactos comprometidos, outbox, personajes, wallets de Almas y PlayerEnergyStates.

- Cada avance actualiza el checkpoint global antes de resolver el lote.
- Al reiniciar, el reloj comienza en el checkpoint global aunque no haya combatientes activos.
- Las migraciones históricas conservan los esquemas anteriores; véase [Almacén compartido de guardado](shared-game-save-store-v1.md) para el mapa de migración completo.
- El checkpoint es monotónico y la frecuencia queda ligada al archivo de guardado.
- Los documentos anteriores a la incorporación de ImpactId/outbox no contienen esos registros históricos.

## 3. Ciclo de vida y registro autoritativo

Hay dos niveles de entrada:

- RegisterCombatant(CombatTemporalState) es el punto de bajo nivel para escenarios y adaptadores que ya construyeron el estado temporal.
- RegisterCombatant(CombatantDefinition) es el camino autoritativo normal: deriva estadísticas, construye recursos y registra la entidad en el instante lógico actual.
- AttachRestoredCombatant(CombatantDefinition) adjunta la definición reconstruida desde el guardado de personajes/encuentros a un estado temporal que el store ya restauró. No reinicializa recursos.
- SetCombatantActive(id, false) conserva el estado pero lo excluye del encuentro.
- SetCombatantActive(id, true) reactiva el estado en el instante actual y actualiza la revisión.

CombatantDefinition.ForPlayer(PlayerCharacter, ...) toma la identidad y los atributos actuales del jugador. Para enemigos y jefes, la capa de contenido suministra rol, atributos usados por el calculador, máximos de Vitalidad por barra, máximo de Postura y política de Deuda. Un jefe usa CombatantRole.Enemy y un perfil de varias barras; no se introduce un rol nuevo que cambie la semántica existente.

CombatantResourceFactory usa máximos derivados cuando el perfil no especifica barras. Los perfiles explícitos permiten que enemigos y jefes mantengan sus propias escalas de Vitalidad. La capacidad y el tiempo de Deuda son obligatorios en la definición para no fijar balance no aprobado.

CreateImpactContext(entityId) genera un contexto solo para una entidad activa cuya definición esté adjunta. Reúne atributos, rol, contratos ofensivos/defensivos/de resonancia, recursos actuales, deuda y revisión. Las estadísticas derivadas se calculan al componer el perfil y se reutilizan; el estado temporal se lee de nuevo al solicitar cada contexto.

Después de reiniciar, el host debe reconstruir las definiciones desde el guardado autoritativo de personajes/contenido y llamar AttachRestoredCombatant para cada entidad que vaya a participar. El archivo temporal de combate no pretende ser el guardado completo del mundo.

## 4. Procesamiento de un paso lógico

El punto de entrada permanece:

~~~~csharp
var result = runtime.AdvanceAndProcess(
    SimulationDuration.FromTicks(ticksForThisStep),
    orderedImpactRequests);
~~~~

El método:
1. valida que el avance sea positivo y que los participantes estén registrados y activos;
2. persiste el nuevo checkpoint global y avanza el reloj lógico;
3. resuelve las solicitudes en el orden determinista suministrado, refrescando recursos, deuda y revisión desde el almacén antes de cada impacto;
4. solo si el lote completo devuelve éxito ejecuta una pasada temporal de recuperación de Postura y descarga de Deuda.

El llamador sigue siendo responsable de construir el lote completo y mantener un orden determinista. El runtime refresca datos temporales; atributos, defensa, ofensiva, equipo y demás datos derivados deben proceder de la definición autoritativa adjunta.

**Importante:** el checkpoint y el reloj ya avanzaron antes de comenzar a resolver los impactos. Si una solicitud falla, el runtime no revierte el checkpoint ni los impactos anteriores que ya se confirmaron. Un error de lote no significa que ningún impacto haya sido aplicado.

RetryTemporalPhase reintenta exclusivamente la fase temporal y nunca vuelve a resolver impactos. Está destinado a conflictos reportados por la pasada temporal después de que el lote de impactos haya concluido correctamente; no es un mecanismo de rollback ni una repetición segura de un lote fallido.

## 5. Atomicidad de impactos y outbox

Cada solicitud tiene un ImpactId estable. El almacén valida las revisiones de todos los participantes afectados antes de modificar cualquiera y persiste en una operación atómica los recursos y Deuda de Impacto, revisiones, ImpactId comprometido, resultado y actualizaciones pendientes de elegibilidad en outbox.

La entrega de outbox es al menos una vez. Si un consumidor falla, RetryImpactOutbox reintenta la notificación sin aplicar daño otra vez. Los sinks de producción deben deduplicar duraderamente por ImpactId.

La atomicidad es por impacto, no por lote completo. Si un impacto posterior falla, los anteriores ya permanecen comprometidos.

## 6. Fase temporal y conflictos

CombatTemporalCoordinator calcula candidatos de recuperación/descarga para combatientes activos y después intenta confirmar cada transición por revisión. Un conflicto de una entidad no revierte las transiciones temporales que ya se confirmaron para otras entidades. El resumen informa procesados, sin cambios y conflictos.

Una pasada temporal puede terminar con un resultado válido que contenga conflictos; el host debe inspeccionar RevisionConflicts y usar RetryTemporalPhase cuando corresponda. El reintento procesa el intervalo lógico pendiente desde LastProcessedAt y no repite el lote de impactos.

## 7. Límites que permanecen abiertos

1. No existe todavía scheduler de acciones ni bucle continuo de juego.
2. El guardado temporal no contiene el modelo completo de personajes, equipo, progresión ni contenido del mundo. El sistema propietario debe reconstruir esos datos y adjuntarlos al cargar.
3. Los perfiles de enemigos/jefes se reciben como definiciones de Application; falta completar los perfiles finales de cada encuentro y su integración con el host de contenido.
4. No existe máquina de estados/cancelaciones de acciones.
5. No se implementan hitboxes, movimiento ni validación geométrica/espacial.
6. La atomicidad es por impacto, no por lote completo.
7. El adaptador JSON coordina una sola instancia del proceso y reescribe el documento completo por mutación; es persistencia durable de referencia, no el almacenamiento final para un mundo de gran escala.
8. Los sinks headless son adaptadores de observación en memoria, no el Event Bus de producción.
9. Un lote fallido puede dejar el checkpoint temporal avanzado y uno o más impactos confirmados; falta un contrato de resultado parcial que facilite al host recuperar esa situación sin ambigüedad.

## 8. Criterio de cierre de la integración autoritativa

La fase queda cubierta cuando las pruebas verifican que jugador, enemigo y jefe pueden ser definidos, registrados, consultados, desactivados, reactivados y rehidratados sin reinicializar su estado temporal; que los contextos se crean desde datos derivados y recursos actuales; y que el runtime conserva las garantías previas de impactos y reloj.

La futura integración con el host de juego debe añadir pruebas de recuperación para fallos a mitad de lote, deduplicación de outbox y conflictos durante la fase temporal.
