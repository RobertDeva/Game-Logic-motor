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

El documento JSON usa el esquema 3 e incluye `CurrentTick` y `TicksPerSecond` globales además del último tick procesado de cada combatiente.

- Cada avance del host actualiza el checkpoint global antes de resolver el lote de impactos.
- Al reiniciar, el reloj comienza en el checkpoint global, incluso si no hay combatientes activos o si algunos permanecen inactivos.
- Los archivos de esquema 1 se siguen aceptando: el checkpoint inicial se migra al mayor `LastProcessedTick` disponible y todos los combatientes antiguos se consideran activos.
- El checkpoint es monotónico; el almacén rechaza que retroceda.
- La frecuencia de ticks se fija al abrir el runtime y queda ligada al archivo de guardado. Reabrirlo con una frecuencia distinta se rechaza, porque alteraría la duración real representada por los ticks.
- Los documentos de esquema 1 y 2 siguen aceptándose; el esquema 1 migra el checkpoint al mayor `LastProcessedTick`, y los archivos anteriores que no tenían frecuencia deben adoptar la frecuencia suministrada al abrirse por primera vez.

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
3. Resuelve las solicitudes en el orden suministrado por el llamador.
4. Solo después de completar correctamente el lote ejecuta una vez recuperación de Postura y descarga de Deuda de Impacto.
5. Devuelve los resultados de impacto y el resumen del pase temporal.

El llamador es responsable de construir el lote completo y mantener un orden determinista. `RetryTemporalPhase()` reintenta exclusivamente el pase temporal después de conflictos de revisión; nunca vuelve a resolver el lote anterior.

## 5. Consumidores conectados

La composición headless registra:

- `CombatantCombatStateConsumer` sobre el almacén JSON compartido, que persiste recursos, deuda y presión pendiente.
- `MuertebenditaEligibilityConsumer` sobre un sink headless en memoria.
- `CombatImpactEventConsumer` sobre un sink headless en memoria.

Los dos últimos sinks son adaptadores de observación para el host headless. No equivalen todavía al Event Bus persistente del mundo ni a un sistema de ejecución de Muertebendita.

## 6. Límites que permanecen abiertos

1. **No hay scheduler de acciones ni bucle continuo de juego.** `Program.cs` inicializa el host y muestra el estado restaurado; un sistema anfitrión debe invocar `AdvanceAndProcess` con cada paso y su lote de impactos.
2. **No hay creación de combatientes de contenido real.** El host exige que el sistema de personajes proporcione identidad, recursos y estadísticas derivadas correctas.
3. **No existe transacción global del lote.** Si se publican varios impactos y una resolución posterior falla, los impactos anteriores ya pueden estar persistidos. Tampoco existe rollback/outbox/idempotencia entre atacante y defensor. Esta sigue siendo la fase independiente de atomicidad.
4. **El adaptador JSON coordina una sola instancia del proceso.** No ofrece bloqueo entre procesos ni entre varias instancias del store; cada mutación reescribe el documento completo. Es una implementación durable de referencia, no la solución final de persistencia para un mundo de gran escala.
5. **Falta validación con contenido real** de jugador, enemigos normales, élites, jefes y colosos, incluidos encuentros con varios impactos en un mismo tick y cargas durante encuentros.

## 7. Criterio de cierre de la integración temporal

La composición y el checkpoint del host ya están implementados y cubiertos por pruebas. La fase se cerrará por completo cuando:

- el scheduler real del juego invoque el host una vez por paso lógico;
- los sistemas de personajes registren, activen y desactiven combatientes con datos derivados autoritativos;
- los lotes de impactos provengan del sistema real de acciones;
- las pruebas end-to-end cubran todos los perfiles de combate y guardado/carga durante encuentros;
- la atomicidad de impactos esté resuelta por el mecanismo transaccional/outbox que corresponda.
