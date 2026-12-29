# Scheduler de acciones por encuentro — v1

**Estado:** scheduler determinista y `CombatActionInputRouter` integrados en el runtime headless. Los impactos programados pueden transportar el intent Block del defensor; el runtime evalúa su acción activa y resuelve la respuesta antes del coordinador central. La geometría física sigue pendiente.  
**Frecuencia objetivo:** 60 ticks lógicos por segundo.  
**Decisiones de autoridad:** COMBAT-003 y COMBAT-005; comportamiento defensivo compartido en `shared-defensive-combat-runtime-v1.md`.

## Objetivo

Coordinar varias acciones temporales dentro de un encuentro y mantener aisladas las ejecuciones de cada combatiente. El scheduler admite más de una acción simultánea por combatiente cuando la combinación está expresamente permitida. No convierte todas las acciones en un único estado excluyente.

El tiempo se expresa en ticks enteros. El scheduler no utiliza reloj de pared ni depende de animaciones o de un motor físico.

## Acciones representadas

- `Offensive`: acción ofensiva.
- `Block`: acción iniciada por la única entrada defensiva Block. La diferencia entre bloqueo sostenido y bloqueo perfecto sigue siendo responsabilidad de la interpretación de entrada y de la resolución del impacto.
- `Dodge`: desplazamiento de esquiva.
- `Jump`: salto.
- `Ability`: habilidad.
- `CombatArt`: arte de combate.
- `Consumable`: uso animado de consumible.
- `Run`: carrera.
- `Interaction`: interacción no combativa representada como acción discreta no ofensiva; su selección sigue la política de último comando COMBAT-010.
- `Traversal`: desplazamiento discreto no compatible con ataques simultáneos por defecto.
- `HookTraversal`: desplazamiento con gancho; un ataque nuevo puede coexistir cuando su perfil declara `IsHookCompatible`.

Cada ejecución conserva su identificador de instancia, combatiente propietario, tipo, línea temporal y perfil de compatibilidad. Las instancias de distintos combatientes avanzan en el mismo tick de encuentro sin compartir su estado interno.

## Compatibilidad concurrente

Las combinaciones especiales se aplican de forma explícita:

| Acción ya activa | Acción solicitada | Requisito |
|---|---|---|
| Dodge | Offensive | El perfil ofensivo declara compatibilidad con esquiva, independientemente del orden de solicitud |
| Jump | Offensive, Block, Ability o CombatArt | El perfil de la acción declara compatibilidad aérea, independientemente del orden de solicitud |
| Run | Offensive, Ability, CombatArt o Consumable | El perfil de la acción declara compatibilidad con carrera, independientemente del orden de solicitud |

Las acciones no incluidas en la tabla no se consideran concurrentes por defecto. La compatibilidad de habilidades, artes y consumibles es un dato declarado por el contenido; no se presupone.

### Restricciones explícitas

- Durante Dodge no se inicia Block, Jump, Ability, CombatArt ni Consumable.
- Durante Jump no se inicia Consumable.
- Consumable no se solapa con acciones ofensivas o defensivas. La excepción es su coexistencia con Run cuando el contenido declara compatibilidad.
- Dodge y Jump no se cancelan ni reemplazan.
- La coexistencia de una acción ofensiva con Dodge no cancela el desplazamiento de esquiva.
- La coexistencia durante Jump no se altera automáticamente por el aterrizaje; la ejecución conserva su propia línea temporal.

## Cancelación, compromiso y admisión

1. Una acción conflictiva puede reemplazarse para un jugador solo cuando su línea temporal declara una ventana de cancelación válida en Startup o Active.
2. La cancelación nunca se acepta durante Recovery.
3. Una acción de Dodge o Jump no se cancela mediante este scheduler.
4. Los enemigos no utilizan la cancelación reactiva del jugador: una acción enemiga comprometida conserva su ejecución.
5. El scheduler no retiene comandos diferidos. `TryScheduleImmediately` intenta iniciar la acción y devuelve `Deferred` cuando no puede hacerlo; la política del actor decide si conserva, sustituye o descarta la intención.
6. La compatibilidad ataque/movimiento es direccional: el movimiento debe estar activo antes de recibirse el ataque. Un ataque nuevo puede coexistir con `Dodge`, `Jump`, `Run` o `HookTraversal` si su perfil lo autoriza; iniciar el movimiento después de un ataque activo no crea coexistencia inversa (el movimiento puede cancelar dentro de la ventana válida o quedar diferido).
7. `AdvanceTo` solo avanza ejecuciones activas y elimina las completadas. Nunca procesa ni inicia solicitudes anteriores.
8. La admisión del jugador se realiza mediante `HeadlessCombatRuntime.PlayerActions`, que implementa COMBAT-010: un ataque pendiente reemplazable y un único comando no ofensivo más reciente por combatiente.
9. Los NPC/enemigos no reciben una FIFO implícita. Cada IA futura deberá aportar su propia política.
10. La API `Schedule` fue retirada. El campo `PendingActions` nullable del DTO se conserva únicamente para leer el formato antiguo y se omite en las capturas nuevas.

### Migración de checkpoints antiguos

Los checkpoints internos versión 1 podían contener `Scheduler.PendingActions`. El host los extrae y conserva en `LegacyQueuedCombatActionCompatibilityPolicy`, que reproduce temporalmente el orden guardado y conserva los IDs de instancia. Esa FIFO es exclusivamente un puente de migración; no recibe comandos nuevos. Los checkpoints versión 2 guardan la política de jugador y la política heredada en el nivel raíz del checkpoint, mientras el scheduler conserva solo acciones activas.

No se inventan ventanas de cancelación ni duraciones de transición. Si el contenido no declara una ventana, la acción no puede reemplazarse mediante cancelación.

## Acciones sin hitbox

El ciclo temporal no es exclusivo de ataques. Bloqueos, esquivas, saltos, carrera y consumibles pueden tener Startup, Active y Recovery sin poseer una hitbox ofensiva.

Por ello, `CombatActionTimelineDefinition` permite una lista vacía de ventanas de contacto y exige que esas acciones declaren `ActivePhaseStartsAtTick`. La propiedad `IsHitboxActive` permanece falsa cuando no hay ventanas de contacto.

Los movimientos de arma existentes siguen derivando el inicio de Active de su primera ventana de contacto; sus datos aprobados no se rebalancean.

## Pruebas incluidas

- Dos instancias reales de `PlayerCharacter` mantienen y avanzan acciones independientes sobre el reloj compartido del `HeadlessCombatRuntime`.
- La desactivación de un combatiente limpia sus acciones activas y solicitudes pendientes.
- Ataque ofensivo compatible durante Dodge, en ambos órdenes de solicitud.
- Bloqueo aéreo compatible durante Jump, en ambos órdenes de solicitud.
- Rechazo de consumible durante Jump.
- Acción incompatible diferida sin retención en el scheduler ni inicio automático al terminar Jump.
- Política COMBAT-010: sustitución del ataque pendiente, prioridad de habilidades especiales y descarte defensivo COMBAT-010-F.
- Persistencia/restauración de pendientes del jugador fuera del scheduler.
- Migración de checkpoints antiguos con FIFO a la política de compatibilidad, conservando IDs y orden.
- Cancelación de jugador dentro de una ventana expresamente declarada.
- Compromiso enemigo que impide cancelar una acción iniciada.
- Rechazo de cancelación durante Recovery.
- Rechazo de avance temporal hacia atrás.

## Validación temporal de impactos

El runtime expone `AdvanceAndProcessScheduled`, que recibe un identificador de instancia de acción junto con el candidato de impacto y, opcionalmente, el intent Block del defensor correspondiente al mismo tick. Antes de resolverlo, verifica que:

1. la acción siga activa para el atacante indicado;
2. la acción sea ofensiva o un arte de combate;
3. la categoría del impacto corresponda al tipo de acción y al rol del atacante;
4. la ventana de hitbox de esa acción esté activa en el tick lógico de resolución.

Una acción en Startup, Recovery, Completed o Cancelled, o un hueco entre ventanas de contacto, no puede producir un impacto por esta ruta.

La ruta comprueba elegibilidad temporal, no colisión geométrica. El llamador debe suministrar un candidato solo después de determinar contacto real. La ruta de bajo nivel `AdvanceAndProcess` se conserva para pruebas y sistemas que ya validan el contacto por su cuenta; el juego debe utilizar la ruta programada para ataques normales y artes de combate.

## Límites de esta entrega

Este scheduler todavía no:
- lee dispositivos físicos ni convierte eventos de hardware en fotogramas normalizados;
- produce movimiento raíz ni actualiza posiciones;
- consulta geometría, hitboxes barridas o colisiones;
- genera candidatos de impacto a partir de geometría ni calcula contacto físico;
- resuelve empujes, esquivas físicas ni contraataques contextuales.

El scheduler coordina el tiempo y la coexistencia de acciones. El runtime físico/adaptador seguirá aportando hechos espaciales normalizados y el núcleo conservará la autoridad de las consecuencias de combate.

## Siguiente integración funcional

1. Conectar los dispositivos del cliente con el router de comandos normalizados.
2. Generar candidatos de impacto mediante geometría y enviarlos por `AdvanceAndProcessScheduled`.
3. Añadir movimiento y consultas geométricas barridas para validar esquiva, salto y contacto real.

Esta especificación describe únicamente lo implementado y las integraciones pendientes; no declara completo el combate jugable.
