# Integración temporal del combate — Mythical Exodus

**Estado:** la composición del host headless ya está implementada. `HeadlessCombatRuntime` conecta el reloj lógico, el almacén JSON durable, los consumidores de impactos, el coordinador central de resolución y `CombatSimulationStepCoordinator`. La ejecución de un juego completo con scheduler de acciones, contenido real de enemigos y ciclo de mundo sigue pendiente.

## 1. Composición real del host

`HeadlessCombatRuntime` se encuentra en `src/MythicalExodus.Headless/Combat/HeadlessCombatRuntime.cs`. Su constructor recibe la ruta del archivo de guardado y los ticks por segundo configurados por el host.

Durante la composición:

1. Abre `JsonCombatTemporalStateStore` y restaura el checkpoint global del reloj lógico.
2. Crea `ManualGameClock` en el instante restaurado, sin consultar el reloj de pared.
3. Crea un único `CalculationCoordinator` y registra los consumidores de estado, elegibilidad de Muertebendita y eventos de impacto.
4. Pasa la misma instancia durable de `JsonCombatTemporalStateStore` como sink de estado de los impactos.
5. Crea `CombatImpactResolutionCoordinator` para resolver impactos.
6. Crea `CombatTemporalCoordinator` y `CombatSimulationStepCoordinator` sobre el mismo reloj y el mismo almacén.

El host no inventa un tick rate. El llamador debe suministrar una frecuencia positiva.

## 2. Checkpoint y restauración del tiempo

El documento JSON usa el esquema 5 e incluye `CurrentTick` y `TicksPerSecond` globales además del último tick procesado de cada combatiente.

- Cada avance del host actualiza el checkpoint global antes de resolver el lote de impactos.
- Al reiniciar, el reloj comienza en el checkpoint global, incluso si no hay combatientes activos o si algunos permanecen inactivos.
- Los archivos de esquema 1 se siguen aceptando: el checkpoint inicial se migra al mayor `LastProcessedTick` disponible y todos los combatientes antiguos se consideran activos.
- El checkpoint es monotónico; el almacén rechaza que retroceda.
- La frecuencia de ticks se fija al abrir el runtime y queda ligada al archivo de guardado. Reabrirlo con una frecuencia distinta se rechaza, porque alteraría la duración real representada por los ticks.
- Los documentos de esquema 1–4 siguen aceptándose; el esquema 1 migra el checkpoint al mayor `LastProcessedTick`, y los archivos anteriores que no tenían frecuencia deben adoptar la frecuencia suministrada al abrirse por primera vez. Los documentos anteriores a v5 no contienen identificadores de impactos comprometidos ni outbox pendiente.

Esto evita reiniciar el reloj a cero y provocar `combat.temporal.clock_moved_backwards` después de cargar una partida.

## 3. Ciclo de vida de los combatientes

El almacén distingue entre estado persistente y participación activa:

- `RegisterCombatant(state)` registra un combatiente nuevo como activo. El estado debe usar el instante lógico actual del host.
- `SetCombatantActive(id, false)` lo excluye de los pases temporales, pero conserva su estado persistente.
- `SetCombatantActive(id, true)` lo reactiva y establece su nuevo punto de partida temporal en el instante lógico actual. Así no recibe recuperación retroactiva por el tiempo que estuvo fuera del encuentro.
- Los impactos solo se aceptan si atacante y defensor están registrados y activos.

Los combatientes inactivos conservan sus recursos, deuda, estadísticas, revisión e indicador de presión. La reactivación conserva el indicador de presión pendiente, pero reinicia el punto temporal.

## 4. Procesamiento de un paso lógico

El punto de entrada del host es:

```csharp
var result = runtime.AdvanceAndProcess(
    SimulationDuration.FromTicks(ticksForThisStep),
    orderedImpactRequests);
```

El método:

1. Valida que el avance sea positivo y que todos los participantes estén activos.
2. Avanza el reloj lógico y persiste el checkpoint global.
3. Resuelve las solicitudes en el orden suministrado por el llamador. Antes de cada resolución refresca recursos, deuda y revisión de atacante y defensor desde el almacén autoritativo, por lo que varios impactos del mismo paso pueden afectar secuencialmente al mismo combatiente aunque las solicitudes se hayan construido con el snapshot inicial.
4. Solo después de completar correctamente el lote ejecuta una vez recuperación de Postura y descarga de Deuda de Impacto.
5. Devuelve los resultados de impacto y el resumen del pase temporal.

El llamador es responsable de construir el lote completo y mantener un orden determinista. Los datos derivados de atributos, defensa y equipamiento deben seguir correspondiendo a los combatientes; el runtime solo refresca los campos temporales y recursos que cambian por los impactos. `RetryTemporalPhase()` reintenta exclusivamente el pase temporal después de conflictos de revisión; nunca vuelve a resolver el lote anterior.

## 5. Atomicidad de impactos y outbox

Cada solicitud de impacto tiene un `ImpactId` estable. Si el llamador reintenta la misma solicitud, debe conservar ese identificador y las revisiones de estado con las que construyó los contextos.

Cada `CombatantImpactContext` incluye `StateRevision`, que debe corresponder a la revisión autoritativa leída del almacén. El sistema de personajes/runtime debe suministrar esa revisión; el valor predeterminado cero solo es válido para combatientes recién registrados.

El coordinador reúne las mutaciones de todos los participantes afectados en un único `CombatantImpactStateBatchConsumerContract`. El almacén valida todas las revisiones antes de modificar nada y persiste en una sola sustitución atómica:

- todos los recursos y valores de Deuda de Impacto de los participantes afectados;
- el avance de revisión de cada participante;
- el `ImpactId` ya comprometido, para que un reintento no aplique daño otra vez;
- el evento de impacto y las actualizaciones de elegibilidad pendientes en la outbox.

Si una revisión está obsoleta, se rechaza el lote completo. No se actualiza ni atacante ni defensor.

La outbox se entrega después del commit. Si falla un consumidor, el mensaje permanece pendiente y `RetryImpactOutbox()` permite reintentar sin volver a aplicar el impacto. Las asignaciones de elegibilidad son repetibles. Todo sink de eventos de producción debe deduplicar por `ImpactId`, ya que puede recibir de nuevo un evento aceptado antes de que se confirme su acuse. Si la entrega pendiente hizo que `AdvanceAndProcess` devolviera fallo, una vez vaciada la outbox el host debe ejecutar también `RetryTemporalPhase()` para completar el intervalo lógico que quedó pendiente.

El esquema JSON actual es v5 y conserva lectura de los esquemas 1–4. La outbox, los identificadores comprometidos y los estados de ambos participantes comparten el mismo documento y la misma operación de reemplazo atómico.

Los sinks de memoria del host headless son adaptadores de prueba/observación; no sustituyen al Event Bus del mundo. Un Event Bus de producción debe ofrecer idempotencia duradera por `ImpactId`.

## 6. Consumidores conectados

Cuando el sink de estado es `ICombatTemporalStateStore`, se registra un único consumidor de lote. Este realiza el commit de todos los participantes y luego despacha la outbox a:

- `IMuertebenditaEligibilitySink`, para actualizar la disponibilidad de ejecución;
- `ICombatImpactEventSink`, para entregar el resultado auditable del impacto.

Cuando se usa un sink de estado no temporal, se conserva la ruta de consumidores individuales de referencia. Esa ruta no ofrece la garantía transaccional multi-combatiente del almacén temporal.

## 7. Límites que permanecen abiertos

1. **No hay scheduler de acciones ni bucle continuo de juego.** `Program.cs` inicializa el host y muestra el estado restaurado; un sistema anfitrión debe invocar `AdvanceAndProcess` con cada paso y su lote de impactos.
2. **No hay creación de combatientes de contenido real.** El host exige que el sistema de personajes proporcione identidad, recursos, estadísticas derivadas y `StateRevision` autoritativos.
3. **La atomicidad es por impacto, no por lote completo.** Si se resuelven varios impactos y una resolución posterior falla, los impactos anteriores ya están comprometidos. El llamador debe conservar el orden determinista y reanudar desde el siguiente impacto pendiente.
4. **El adaptador JSON coordina una sola instancia del proceso.** No ofrece bloqueo entre procesos ni entre varias instancias del store; cada mutación reescribe el documento completo. Es una implementación durable de referencia, no la solución final de persistencia para un mundo de gran escala.
5. **Falta validación con contenido real** de jugador, enemigos normales, élites, jefes y colosos, incluidos encuentros con varios impactos en un mismo tick y cargas durante encuentros.

## 8. Criterio de cierre de la integración temporal

La composición, el checkpoint del host, el commit atómico por impacto y la outbox durable están implementados y cubiertos por pruebas. La integración temporal se cerrará por completo cuando:

- el scheduler real del juego invoque el host una vez por paso lógico;
- los sistemas de personajes registren, activen y desactiven combatientes con datos derivados y revisiones autoritativas;
- los lotes de impactos provengan del sistema real de acciones;
- los sinks de producción implementen deduplicación duradera por `ImpactId`;
- las pruebas end-to-end cubran todos los perfiles de combate y guardado/carga durante encuentros.
