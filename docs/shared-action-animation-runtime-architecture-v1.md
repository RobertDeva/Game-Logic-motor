# Núcleo compartido de acciones y animaciones — arquitectura v1

**Estado:** runtime genérico integrado como fuente temporal del adaptador de combate; checkpoint host schema 4 con outbox durable de eventos temporales y avance transaccional del runtime.
**Rama de trabajo:** `refactor/combat-scheduler-neutral-admission-v1`
**Alcance:** Mythical Exodus primero; diseño reutilizable para el framework multijuegos.

## 1. Decisión fundamental

El scheduler no pertenece al combate. El sistema compartido será un **Action & Animation Runtime** reutilizable por cualquier subsistema que necesite coordinar acciones temporales, fases, interrupciones, concurrencia o eventos sincronizados con una animación.

El combate será un adaptador/consumidor de ese runtime. Sus reglas no se trasladan al núcleo genérico.

El runtime es lógico y determinista: no depende de un motor gráfico, Animator, GameObject, físicas del motor, reloj de pared ni dispositivos de entrada.

## 2. Responsabilidades del núcleo compartido

El núcleo compartido puede proporcionar únicamente mecanismos transversales:

- Reloj lógico determinista basado en ticks y avance monotónico.
- Identidad estable de cada instancia de ejecución.
- Definiciones temporales y creación de ejecuciones concretas.
- Fases de ejecución y transiciones de ciclo de vida.
- Avance, finalización, cancelación e interrupción mediante primitivas explícitas.
- Coordinación de varias ejecuciones y de sus recursos/canales exclusivos cuando la regla sea declarada por el consumidor.
- Eventos temporales sincronizados con la línea temporal de una acción.
- Captura y restauración de las ejecuciones activas.
- Notificaciones de cambio aptas para checkpoint atómico.

No decide qué comando tiene prioridad, qué entrada se conserva, qué acción puede sustituir a otra según el diseño de un sistema, ni qué significa una acción para el juego.

## 3. Definiciones, ejecuciones y timelines

Se distinguen tres conceptos:

1. **Action definition:** identidad y configuración inmutable/reutilizable de una acción. No es una ejecución.
2. **Action timeline:** descripción temporal independiente de una instancia concreta: duración, fases, eventos y ventanas opcionales. No debe exigir hitboxes ni movimiento raíz.
3. **Action execution:** instancia identificable que enlaza una definición/timeline con un actor, tick inicial, tick actual y estado de ciclo de vida.

Una acción puede no tener animación. Una animación puede aportar eventos sincronizados a una acción, pero no es requisito para ejecutar una acción lógica.

Los conceptos específicos (hitbox, contacto, postura, movimiento raíz de arma, ventana de cancelación de combate) serán extensiones o datos del adaptador de combate, no requisitos del tipo genérico.

## 4. Integración de animaciones

La capa compartida no reproduce ni renderiza animaciones. Expone una línea temporal/eventos lógicos que un adaptador de presentación puede consumir.

El contenido de animación puede declarar eventos en ticks o tiempos normalizados convertidos de forma determinista a ticks. Los eventos pueden representar, por ejemplo:

- inicio/fin de una pose o segmento;
- puntos de sincronización;
- activación de un canal visual;
- señales para que un sistema consumidor evalúe un efecto lógico.

Un evento temporal no aplica por sí mismo daño, movimiento, consumo de recursos ni mutaciones del mundo. El subsistema propietario valida y ejecuta el efecto correspondiente.

El runtime devuelve todos los marcadores cruzados al avanzar, incluso si el consumidor avanza varios ticks de una vez. Los marcadores del tick inicial pueden consultarse inmediatamente después de iniciar la acción. Así, un adaptador de presentación puede sincronizar cues de animación sin que el runtime reproduzca ni interprete recursos gráficos.

No se duplicará el sistema de movimiento de armas existente. Primero se identificarán sus modelos de movimiento/pose y se conectarán mediante un adaptador compatible.

**Inventario del repositorio actual:** no se encontró un subsistema genérico de reproducción/presentación de animaciones ni una integración con Animator/AnimationClip o motor gráfico. `CombatWeaponPoseTrack` es un track discreto de poses exactas de arma utilizado para geometría y validación de impactos; no es un clip visual genérico y permanece en el dominio de combate. Por tanto, el runtime ofrece ya marcadores temporales consumibles por futuros adaptadores, pero no se inventará una capa de renderizado ni se moverá el track de colisión al núcleo genérico.

## 5. Políticas externas de admisión y concurrencia

La admisión y las reglas de prioridad pertenecen a políticas de cada sistema o actor.

Ejemplos de consumidores futuros:

- Combate: COMBAT-010 y las reglas de compatibilidad de acciones de combate.
- Movimiento y traversal: reglas de locomoción, salto, escalada, balanceo y gancho.
- Interacciones: abrir, recoger, usar, activar o manipular objetos.
- NPC/IA: selección, interrupción y retención de intenciones.
- Profesiones: secuencias de fabricación, reparación, cocina y otras tareas temporales.
- Sistemas narrativos/eventos: secuencias de acciones sincronizadas con eventos del mundo.

Los ejemplos son consumidores posibles, no una orden de implementar todos ahora.

El núcleo no tendrá una FIFO genérica ni retendrá automáticamente comandos diferidos. La política externa decide si conserva, sustituye, prioriza o descarta una intención. El runtime solo ejecuta acciones admitidas explícitamente.

Las reglas de concurrencia del núcleo deben expresarse como recursos/canales o restricciones declaradas y neutrales. No deben contener enums, roles, prioridades o excepciones de combate.

## 6. Adaptador de combate

El combate conserva sus modelos y políticas específicos:

- `CombatActionTimelineDefinition` puede seguir describiendo ventanas de hitbox, cancelación y movimiento raíz como extensión del timeline común.
- `CombatScheduledActionKind` y `CombatActionConcurrencyProfile` son conceptos del adaptador de combate, no del runtime compartido.
- Las reglas direccionales de compatibilidad ataque/movimiento siguen siendo responsabilidad de la política/adaptador de combate.
- COMBAT-010 permanece en `PlayerCombatActionAdmissionPolicy`.
- La IA enemiga tendrá su propia política; no recibe una cola implícita.
- El cálculo de impactos, geometría, postura, recursos y efectos sigue fuera del runtime compartido.

La adaptación debe preservar las reglas ya aprobadas y la semántica de los checkpoints.

## 7. Persistencia

El host posee una única instancia de `ActionExecutionRuntime` e inyecta esa misma instancia en el adaptador de combate; los futuros adaptadores temporales se conectarán a esa instancia, no crearán relojes propios. El runtime captura su reloj, secuencia de IDs, ejecuciones activas, reservas de IDs pertenecientes a políticas externas y outbox de marcadores temporales pendientes. El host valida que las reservas persistidas coincidan exactamente con las intenciones pendientes de cada política.

Cada política conserva su propio estado pendiente en su snapshot. El host/compositor reúne runtime y políticas en un checkpoint atómico. Los eventos solo se reconocen después de que el consumidor haya confirmado todos los efectos correspondientes a su lote.

La migración de checkpoints antiguos debe conservar IDs, orden y significado. La FIFO heredada solo existe como puente de migración para estados antiguos; no se convierte en una política genérica nueva.

Los esquemas de runtime checkpoint y de guardado de partida continúan siendo versiones independientes.

## 8. Límites de arquitectura

- Domain no depende de Application, Infrastructure ni Headless.
- Application depende de Domain; el runtime genérico no importa namespaces de Combat.
- Infrastructure implementa puertos y persistencia; no contiene políticas de admisión.
- Headless/composition root conecta runtime genérico, políticas y adaptadores concretos.
- Ninguna dependencia de Unity, Unreal u otro motor entra en Domain o Application.
- No se crea un proyecto de abstracciones separado sin necesidad demostrada.
- No se introducen sistemas genéricos especulativos: cada extensión debe responder a un consumidor real.

## 9. Secuencia de migración

1. **Inventario y contratos:** localizar todas las dependencias actuales del scheduler, timelines, acciones, poses y datos de animación. Identificar qué es realmente transversal y qué es combate.
2. **Núcleo temporal genérico:** introducir reloj, timeline, ejecución, ciclo de vida, IDs y snapshot sin conceptos de combate. **Base implementada.**
3. **Runtime compartido:** trasladar la coordinación de ejecuciones activas y recursos/canales neutrales. No incluir admisión ni FIFO. **Reloj, IDs, ejecuciones activas, cancelación, snapshots y emisión de marcadores temporales implementados.**
4. **Adaptador de combate:** migrar el scheduler actual a un adaptador de combate sobre el runtime compartido; conservar COMBAT-010 y las reglas de concurrencia aprobadas. **El runtime compartido ya es la fuente de verdad de las ejecuciones activas; el adaptador conserva únicamente los metadatos y reglas de combate.**
5. **Animación:** conectar los datos de movimiento/pose actuales a eventos/timelines lógicos compartidos, sin acoplar el núcleo a renderizado. **Pendiente la adaptación de los tracks de pose existentes y el contrato concreto del adaptador de presentación.**
6. **Persistencia y migración:** adaptar snapshots y checkpoints manteniendo compatibilidad con versiones anteriores. **Implementado el snapshot genérico `ActionRuntime` como sección explícita del checkpoint del host (schema 4), incluyendo el outbox de eventos temporales pendientes, la siguiente secuencia de evento y los IDs reservados por políticas externas. El host valida que las reservas coincidan con los snapshots de políticas; la restauración reconstruye las reservas de forma compatible para esquemas anteriores. Los checkpoints schema 1/2/3 siguen usando la ruta de compatibilidad anterior; los eventos no reconocidos no pueden recuperarse de snapshots antiguos porque esos esquemas no los almacenaban.**
7. **Validación:** pruebas de contrato del runtime genérico, pruebas de adaptación de combate, restauración y migración; compilación Release y suite completa. No declarar finalizado hasta que CI valide el HEAD final.

Cada fase debe dejar la rama compilable y preservar el comportamiento existente. No se fusionará el PR sin autorización explícita.

## 10. Criterios de aceptación

- El proyecto genérico no contiene referencias a `Combat`, `CombatantRole`, hitboxes, daño, postura ni COMBAT-010.
- Un consumidor no combativo puede crear, avanzar, cancelar y restaurar acciones usando el runtime compartido sin referenciar el módulo de combate.
- El runtime no admite ni almacena comandos pendientes por decisión propia.
- Las políticas externas pueden mantener snapshots propios coordinados con el runtime.
- El host persiste una sección genérica `ActionRuntime` separada del snapshot específico de combate; la restauración comprueba la coherencia entre ambas representaciones.
- El outbox valida al restaurarse que cada marcador esté definido en el timeline, que su tick absoluto corresponda al relativo y que los eventos de una instancia compartan actor, acción e inicio.
- El dispatcher entrega grupos completos y solo reconoce cada grupo después de que el consumidor confirme su commit durable.
- El adaptador de combate conserva las reglas aprobadas y todas las pruebas existentes relevantes.
- Los eventos de timeline pueden ser consumidos por una capa de animación sin dependencia de motor.
- El avance es determinista y monotónico; no utiliza reloj de pared.
- La migración preserva los checkpoints antiguos sin pérdida silenciosa de acciones.

## 11. Atomicidad de cada acción

La atomicidad no significa que el runtime pueda revertir arbitrariamente efectos externos. Significa que cada transición lógica se prepara por completo antes de publicarse y que los resultados temporales no se pierden si el consumidor falla.

- **Inicio:** valida actor, definición, ID y marcadores de tick inicial antes de publicar la ejecución. La ejecución, los marcadores iniciales, la secuencia y el consumo de la reserva se preparan en colecciones candidatas y se publican juntos. El ID consumido no puede reutilizarse después de completar o cancelar la acción.
- **Avance:** calcula en memoria candidata todas las ejecuciones y todos los marcadores del intervalo, incluyendo las nuevas colecciones de estado. Solo después de terminar correctamente esos cálculos intercambia las referencias del estado, publicando conjuntamente el nuevo reloj, las ejecuciones supervivientes y el outbox. Un fallo previo al punto de commit deja intacto el estado anterior.
- **Eventos:** cada marcador tiene una secuencia monotónica. Los marcadores del inicio y los cruzados por avances se guardan como pendientes y se incluyen en el snapshot. Un reintento puede volver a entregarlos; por eso el contrato es al menos una vez y exige deduplicación por secuencia.
- **Reconocimiento:** se validan todas las secuencias antes de retirar ninguna. Los eventos pendientes de una misma acción se reconocen como grupo, no parcialmente. `GetPendingEventBatches` entrega directamente esos grupos al consumidor.
- **Consumidores:** `ActionTimelineEventOutboxDispatcher` entrega cada grupo completo a `IActionTimelineEventBatchConsumer`. El consumidor debe aplicar todos los efectos del grupo mediante reducers puros sobre estado inmutable o una transacción durable verificable y retornar únicamente después del commit. El dispatcher reconoce el grupo solo después de ese retorno; si el consumidor falla, el grupo permanece pendiente y los siguientes no se entregan en esa pasada. La entrega es al menos una vez: el consumidor debe deduplicar por secuencia porque un fallo entre su commit y el reconocimiento puede provocar una repetición. El runtime no promete rollback de mutaciones externas ni exactamente-una-vez en sistemas ajenos.
- **Reservas:** cuando una política sustituye, descarta o rechaza una intención pendiente, libera su ID reservado. El checkpoint schema 4 valida que no existan reservas huérfanas ni intenciones pendientes sin reserva.
- **Acciones independientes:** el fallo al preparar una acción no debe publicar parcialmente esa acción. La política de consumidor decide si el fallo aborta también otras acciones concurrentes; el runtime no inventa esa política.

El outbox se incorpora al checkpoint schema 4. El snapshot de esquemas anteriores puede migrarse, pero no puede reconstruir marcadores pendientes que nunca fueron persistidos.
