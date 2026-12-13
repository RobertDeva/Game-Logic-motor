# Scheduler de acciones por encuentro — v1

**Estado:** scheduler determinista de líneas temporales implementado en la capa Application; integración con el runtime headless y con impactos físicos pendiente.  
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

Cada ejecución conserva su identificador de instancia, combatiente propietario, tipo, línea temporal y perfil de compatibilidad. Las instancias de distintos combatientes avanzan en el mismo tick de encuentro sin compartir su estado interno.

## Compatibilidad concurrente

Las combinaciones especiales se aplican de forma explícita:

| Acción ya activa | Acción solicitada | Requisito |
|---|---|---|
| Dodge | Offensive | El perfil ofensivo declara compatibilidad con esquiva |
| Jump | Offensive, Block, Ability o CombatArt | El perfil de la acción declara compatibilidad aérea |
| Run | Offensive, Ability, CombatArt o Consumable | El perfil de la acción declara compatibilidad con carrera |

Las acciones no incluidas en la tabla no se consideran concurrentes por defecto. La compatibilidad de habilidades, artes y consumibles es un dato declarado por el contenido; no se presupone.

### Restricciones explícitas

- Durante Dodge no se inicia Block, Jump, Ability, CombatArt ni Consumable.
- Durante Jump no se inicia Consumable.
- Consumable no se solapa con acciones ofensivas o defensivas. La excepción es su coexistencia con Run cuando el contenido declara compatibilidad.
- Dodge y Jump no se cancelan ni reemplazan.
- La coexistencia de una acción ofensiva con Dodge no cancela el desplazamiento de esquiva.
- La coexistencia durante Jump no se altera automáticamente por el aterrizaje; la ejecución conserva su propia línea temporal.

## Cancelación, compromiso y cola

1. Una acción conflictiva puede reemplazarse para un jugador solo cuando su línea temporal declara una ventana de cancelación válida en Startup o Active.
2. La cancelación nunca se acepta durante Recovery.
3. Una acción de Dodge o Jump no se cancela mediante este scheduler.
4. Los enemigos no utilizan la cancelación reactiva del jugador: una acción enemiga comprometida conserva su ejecución.
5. Si no existe una combinación concurrente ni una cancelación válida, la solicitud se conserva en una cola FIFO del combatiente y comienza cuando la acción incompatible termina.
6. Las solicitudes prohibidas expresamente —por ejemplo, consumible durante salto o esquiva— se rechazan en vez de convertirse en una acción concurrente.

No se inventan ventanas de cancelación ni duraciones de transición. Si el contenido no declara una ventana, la acción no puede reemplazarse mediante cancelación.

## Acciones sin hitbox

El ciclo temporal no es exclusivo de ataques. Bloqueos, esquivas, saltos, carrera y consumibles pueden tener Startup, Active y Recovery sin poseer una hitbox ofensiva.

Por ello, `CombatActionTimelineDefinition` permite una lista vacía de ventanas de contacto y exige que esas acciones declaren `ActivePhaseStartsAtTick`. La propiedad `IsHitboxActive` permanece falsa cuando no hay ventanas de contacto.

Los movimientos de arma existentes siguen derivando el inicio de Active de su primera ventana de contacto; sus datos aprobados no se rebalancean.

## Pruebas incluidas

- Dos combatientes Player mantienen y avanzan acciones independientes sobre el mismo reloj.
- Ataque ofensivo compatible durante Dodge.
- Bloqueo aéreo compatible durante Jump.
- Rechazo de consumible durante Jump.
- Cola FIFO que inicia una acción al terminar Jump.
- Cancelación de jugador dentro de una ventana expresamente declarada.
- Compromiso enemigo que impide cancelar una acción iniciada.
- Rechazo de cancelación durante Recovery.
- Rechazo de avance temporal hacia atrás.

## Límites de esta entrega

Este scheduler todavía no:

- está conectado al `HeadlessCombatRuntime`;
- interpreta por sí mismo los fotogramas de entrada de Block;
- produce movimiento raíz ni actualiza posiciones;
- consulta geometría, hitboxes barridas o colisiones;
- crea lotes de impactos ni llama a `CombatImpactResolutionCoordinator`;
- resuelve empujes, esquivas físicas, bloqueos, daño o Postura.

El scheduler coordina el tiempo y la coexistencia de acciones. El runtime físico/adaptador seguirá aportando hechos espaciales normalizados y el núcleo conservará la autoridad de las consecuencias de combate.

## Siguiente integración funcional

1. Conectar el scheduler al runtime headless y al reloj lógico ya existente.
2. Crear dos instancias reales de PlayerCharacter en un encuentro de prueba.
3. Traducir las entradas de ataque y Block a solicitudes de acción y vincular la ventana activa con el impacto.
4. Resolver impactos de ambos combatientes mediante el coordinador existente, preservando la atomicidad de cada impacto.
5. Añadir movimiento y consultas geométricas barridas para validar esquiva, salto y contacto real.

Esta especificación describe únicamente lo implementado y las integraciones pendientes; no declara completo el combate jugable.
