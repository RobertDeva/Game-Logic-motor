# Neutralización de la admisión del scheduler — plan de refactorización v1

**Estado:** auditoría completada; primera etapa de aislamiento por combatiente y admisión inmediata del router implementada parcialmente. La retirada total de FIFO y la migración de persistencia siguen pendientes.
**Base:** `feature/combat-player-input-admission-v1` en `030217e1ed38abfd9f3bc6df04f82babc0fe33b0`.
**Alcance:** retirar del scheduler la política implícita de espera FIFO y dejar la selección/admisión de comandos en políticas explícitas.

## 1. Decisión arquitectónica

El scheduler no debe imponer FIFO al jugador, NPC ni enemigos. Tampoco debe seleccionar automáticamente «el siguiente comando» por el mero orden de llegada.

Responsabilidades:

- **Entrada:** recibe una intención normalizada.
- **Política de admisión:** decide aceptar, reemplazar, descartar, conservar para reintento o rechazar la intención.
- **Scheduler:** intenta iniciar una acción admitida, valida compatibilidad temporal y cancelación, y avanza las ejecuciones activas.
- **Persistencia:** cada política persiste su propio estado pendiente; el scheduler persiste únicamente su reloj, combatientes y acciones activas.

No se define en este documento una política para NPC o enemigos. Cada comportamiento futuro deberá elegir una política explícita según su diseño.

## 2. Hallazgos verificados en la implementación actual

En la rama auditada:

1. `CombatEncounterActionScheduler` contiene `Dictionary<EntityId, Queue<PendingAction>>`.
2. `Schedule()` encola automáticamente una solicitud cuando ya hay una solicitud pendiente o cuando `TryStart()` no puede comenzar la acción.
3. `AdvanceTo()` llama a `ProcessAllPending()`; las solicitudes se reintentan y comienzan en orden FIFO.
4. `CaptureState()` serializa las solicitudes como `PendingActions`; `RestoreState()` las reintroduce en las colas.
5. `SetCombatantActive(false)` limpia tanto acciones activas como pendientes.
6. `CombatActionInputRouter.Submit()` llama a `Schedule()`, mientras `SubmitImmediately()` evita la cola.
7. Las pruebas de `CombatEncounterActionSchedulerTests` verifican explícitamente el inicio automático de acciones encoladas para jugadores y enemigos.
8. `docs/combat-encounter-action-scheduler-v1.md` documenta esa cola como comportamiento heredado y reconoce que no debe representar la política de entrada libre del jugador.
9. `docs/combat-free-action-command-policy-v1.md` establece que solo ataques fuertes/débiles tienen una plaza pendiente y que las demás acciones no deben acumularse en FIFO.

La implementación actual, por tanto, contradice la separación de responsabilidades ya descrita en la documentación funcional.

## 2.1 Cambios implementados en esta rama

1. El estado mutable de cada combatiente quedó encapsulado en `CombatantActionState`, que agrupa rol, actividad, ejecuciones activas y solicitudes heredadas en transición. El scheduler mantiene un único reloj compartido; no se crea un scheduler por actor.
2. `CombatActionInputRouter.Submit()` utiliza admisión inmediata. Una solicitud diferida del jugador no se almacena en la FIFO del scheduler.
3. Se añadió una prueba que comprueba que el router del jugador devuelve `Deferred` sin retener el comando cuando existe una acción comprometida.
4. Las pruebas previas ya cubren dos combatientes avanzando ejecuciones independientes sobre el mismo reloj de encuentro.

**Límite actual:** `Schedule()` y el procesamiento FIFO heredado todavía existen para consumidores antiguos. `CombatEncounterActionSchedulerState` conserva `PendingActions`; no se ha eliminado ni migrado ese formato. Por tanto, esta rama todavía no cumple el criterio final de scheduler neutral.

## 3. API objetivo del scheduler

El scheduler debe ofrecer una operación de intento inmediato, sin almacenamiento de comandos diferidos:

- Validar identidad, tipo, registro y actividad del combatiente.
- Evaluar compatibilidad con las acciones activas.
- Aplicar las reglas de cancelación autorizadas.
- Iniciar la acción si es admisible.
- Devolver un resultado explícito si se inicia, inicia concurrentemente, reemplaza otra acción, se difiere o se rechaza.
- No conservar internamente la solicitud diferida.

Un resultado `Deferred` significa que el scheduler no ha aceptado ni almacenado la intención. La política que hizo la solicitud decide qué hacer después.

`AdvanceTo()` solo avanza y elimina ejecuciones activas. No procesa comandos pendientes.

No debe existir una API ambigua `Schedule()` que parezca una admisión simple pero que, como efecto lateral, almacene solicitudes en una cola universal.

## 4. Políticas externas

Una política externa podrá mantener el estado que realmente necesite. Ejemplos posibles, no decisiones de diseño de NPC:

- Último comando recibido.
- Una plaza para un ataque pendiente.
- Prioridad por categoría.
- Cola limitada.
- FIFO explícito.
- Descarte inmediato.
- Reintento condicionado.

No se implementarán todas por anticipado. Solo se crearán las que tengan un consumidor real y reglas aprobadas.

La política de Mythical Exodus del jugador deberá implementar COMBAT-010 sin trasladar al scheduler el almacenamiento del ataque pendiente ni el selector de último comando.

## 5. Persistencia y migración

El estado actual del scheduler incluye `PendingActions`. Eliminar la cola sin tratar este campo provocaría una ruptura de restauración.

Antes de retirar el campo se debe:

1. Identificar la versión/formato real de los checkpoints y cómo se versionan actualmente.
2. Definir cómo se leen checkpoints antiguos que contienen acciones pendientes.
3. Evitar descartar silenciosamente acciones guardadas.
4. Mover a una política externa únicamente los estados pendientes cuyo significado esté definido.
5. Asegurar que la captura/restauración del scheduler y de las políticas forme una unidad coherente.
6. Mantener las guardias de mutación y la escritura atómica del checkpoint.
7. Probar restauración con acciones activas, políticas con estado pendiente, combatientes inactivos y ticks pendientes.

No se introducirá una FIFO de compatibilidad como comportamiento por defecto. Cualquier tratamiento transitorio de saves antiguos debe quedar identificado como migración y no convertirse en política para nuevas partidas.

## 6. Plan de implementación incremental

### Incremento A — aislar la admisión
- Renombrar o sustituir la API de planificación ambigua por un intento de admisión inmediato.
- Hacer que un conflicto no cancelable produzca `Deferred` sin almacenamiento.
- Eliminar el procesamiento automático de pendientes de `AdvanceTo()`.
- Mantener intactas las reglas de compatibilidad y ventanas de cancelación.

### Incremento B — adaptar consumidores
- Revisar todas las llamadas a `Schedule()`.
- Sustituirlas por la política explícita que corresponda.
- No asignar FIFO a NPC/enemigos sin una decisión de comportamiento.
- Mantener el router de jugador separado de las políticas de IA.

### Incremento C — persistencia
- Separar el snapshot de ejecución del snapshot de cada política.
- Migrar checkpoints antiguos de forma explícita.
- Validar guardado/restauración en el runtime headless.

### Incremento D — pruebas y CI
- Demostrar que un comando diferido no queda almacenado en el scheduler.
- Demostrar que `AdvanceTo()` nunca inicia por su cuenta una solicitud previa.
- Demostrar que dos actores pueden utilizar políticas distintas.
- Demostrar que la política FIFO, si se crea como implementación explícita de prueba, solo ordena cuando se inyecta expresamente.
- Mantener las pruebas de COMBAT-010 y de cancelación/compatibilidad.
- Ejecutar la suite completa y benchmarks mediante CI.

## 7. Restricciones de seguridad del cambio

- No modificar fórmulas de combate, daño, postura, recursos ni balance.
- No cambiar ventanas temporales ni reglas aprobadas de cancelación.
- No cambiar COMBAT-010-A..F.
- No interpretar `Deferred` como «se ejecutará luego»; significa que el scheduler no retiene la solicitud.
- No eliminar estado persistido sin migración.
- No fusionar PR sin autorización expresa.

## 8. Criterio de finalización

La refactorización estará completa cuando el scheduler solo gestione ejecuciones activas, no exista ninguna cola de admisión implícita, cada consumidor tenga una política identificable y persistible cuando sea necesario, los checkpoints antiguos estén tratados sin pérdida silenciosa y CI valide los escenarios principales.
