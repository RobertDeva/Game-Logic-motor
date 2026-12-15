# Integración de la política de comandos del jugador — diseño técnico v1

**Estado:** diseño técnico inicial; pendiente de implementación y validación.  
**Base de código inspeccionada:** `fd262815280fc9c5eb59b2b954474047c6eb77e8`.  
**Rama de trabajo:** `feature/combat-player-input-policy-v1`.  
**Alcance:** integrar COMBAT-010-A..F en el runtime de Mythical Exodus sin cambiar las reglas aprobadas de combate, las fórmulas ni el scheduler genérico usado por planificación interna.

## 1. Hallazgo confirmado

La implementación actual no aplica COMBAT-010 como política de entrada:

- `CombatActionInputRouter.Submit` valida la correspondencia entre solicitud y timeline y delega inmediatamente en `CombatEncounterActionScheduler.Schedule`.
- `CombatEncounterActionScheduler` mantiene una cola FIFO por combatiente para toda acción que no pueda comenzar de inmediato.
- El scheduler puede cancelar acciones de jugador dentro de ventanas declaradas, pero no conoce la diferencia entre ataque pendiente, último comando no combativo y comando continuo de caminar.
- `SubmitBlockInput` interpreta el input de bloqueo y evita duplicar la acción Block, pero no administra el descarte/prioridad del ataque pendiente de COMBAT-010.
- El checkpoint persistente de `HeadlessCombatRuntime` incluye el estado del scheduler, simulación espacial, ledger de impactos, contactos y manifiesto de assets. No incluye una política separada de comandos.

La cola FIFO del scheduler sí tiene usos válidos para solicitudes internas/NPC y debe conservarse. No debe seguir siendo el mecanismo de almacenamiento de comandos del jugador.

## 2. Separación de responsabilidades

La integración tendrá tres responsabilidades explícitas:

1. **Política de entrada del jugador:** recibe comandos normalizados, conserva el ataque pendiente único y el último comando no combativo, reemplaza o descarta selecciones según COMBAT-010 y mantiene caminar como estado continuo independiente.
2. **Admisión de acciones:** determina si una selección puede comenzar ahora, si puede cancelar un ataque dentro de una ventana válida, si es compatible con un movimiento ya iniciado o si debe permanecer seleccionada hasta que termine la acción activa. Las comprobaciones contextuales y precondiciones deben fallar de forma cerrada.
3. **Scheduler de encuentro:** conserva el reloj lógico, las ejecuciones activas, las concurrencias declaradas y la cola FIFO interna que todavía necesiten NPC/sistemas. No decide qué comando de jugador debe conservarse.

No se convertirá `CalculationCoordinator` en coordinador de acciones; ambos mecanismos no tienen relación funcional.

## 3. Modelo de estado propuesto

La política será determinista y por combatiente. Su estado serializable debe incluir:

- Identidad del combatiente.
- Cero o un ataque pendiente (identificador de acción, tipo fuerte/débil, timeline/contenido necesario y perfil de concurrencia).
- Cero o un comando discreto más reciente no ejecutado, sin cola FIFO.
- Estado continuo de caminar, separado de los comandos discretos.
- Secuencia monotónica de entrada para resolver reemplazos y mantener orden determinista.
- Referencia/identificador de la acción activa que condiciona la selección, si la política necesita correlacionarla.

El estado no debe duplicar el progreso temporal de las acciones activas: ese progreso sigue perteneciendo al scheduler. La política conserva intenciones aún no admitidas.

La serialización debe tener una versión explícita o una estrategia compatible con checkpoints antiguos. Al restaurar, se validarán identificadores, tipos, referencias de contenido y cardinalidades. Un estado inválido no se debe reparar silenciosamente ni ejecutar comandos ambiguos.

## 4. Reglas de transición obligatorias

### 4.1 Ataques

- Solo ataque fuerte y débil pueden ocupar el espacio de ataque pendiente.
- Capacidad exacta: un ataque pendiente; el ataque activo no ocupa ese espacio.
- Una nueva entrada de ataque reemplaza el pendiente anterior.
- Cuando el ataque pendiente comienza, se retira del estado pendiente.
- La política no puede enviar un segundo ataque ofensivo al FIFO genérico del scheduler como sustituto del espacio pendiente.
- Si un movimiento compatible ya comenzó, una nueva entrada de ataque puede admitirse según el perfil contextual.
- Un ataque recibido antes de comenzar un desplazamiento distinto de caminar no se conserva para ejecutarse automáticamente durante ese desplazamiento; se descarta al comenzar dicho desplazamiento.

### 4.2 Acciones no combativas

- Se conserva un solo comando no combativo más reciente.
- Una entrada nueva reemplaza la selección no ejecutada anterior.
- La recepción de una entrada no cancela por sí sola una acción activa.
- Una acción no combativa que ya comenzó no se cancela ni se reemplaza por otra entrada.
- Si la acción activa no permite comenzar la nueva selección, esta permanece como la única selección pendiente de esa política y se intenta admitir cuando la acción activa termina.

### 4.3 Defensa y COMBAT-010-F

- Si la defensa llega dentro de una ventana válida que autoriza cancelar el ataque activo, la transición de cancelación ya aprobada se aplica y se descarta el ataque pendiente.
- Si el ataque activo ya está fuera de su ventana de cancelación, continúa hasta completar su timeline.
- En ese segundo caso, la defensa queda seleccionada como siguiente acción y el ataque pendiente se descarta inmediatamente.
- La llegada de la defensa no amplía ni reabre la ventana de cancelación.
- La defensa debe comenzar antes que cualquier ataque que hubiera estado pendiente.

### 4.4 Habilidad especial

- Una habilidad especial tiene precedencia sobre ataques.
- Al comenzar su ejecución, descarta el ataque pendiente.
- Una habilidad especial iniciada no puede cancelarse.
- La política no debe inferir que una mera entrada de habilidad ya canceló una acción activa: el comienzo debe ser admitido por las reglas temporales y contextuales correspondientes.

### 4.5 Caminar

- Caminar es entrada continua independiente.
- No ocupa el espacio de ataque pendiente ni el selector de comando discreto.
- Las direcciones opuestas del mismo eje se neutralizan.
- El estado de caminar debe sobrevivir a la recepción de comandos discretos compatibles sin convertirse en una cola.

## 5. Cambios de API que deben evaluarse antes de implementarse

La política no debe llamar a `Schedule` para una acción que todavía no puede comenzar, porque `Schedule` la incorporaría a la cola FIFO. La integración requiere una operación de admisión inmediata y explícita, o una separación equivalente entre “intentar iniciar ahora” y “encolar para planificación interna”.

La operación de admisión debe distinguir al menos:

- iniciada;
- iniciada concurrentemente;
- reemplazó/canceló un ataque dentro de ventana autorizada;
- bloqueada temporalmente por una acción comprometida;
- rechazada por incompatibilidad contextual o precondición inválida.

Una solicitud bloqueada temporalmente permanece en la política de comandos, no en la cola FIFO genérica. El identificador de instancia de acción debe seguir siendo único y monotónico, incluso si se descarta una solicitud antes de comenzar.

Antes de ampliar el scheduler se debe comprobar el efecto sobre:
- restauración de `CombatEncounterActionSchedulerState`;
- orden determinista de `ProcessPending`;
- NPC y acciones internas;
- root motion;
- guardia de mutación durante ticks durables;
- API actual de impactos programados que exige que la acción referenciada esté activa y dentro de su ventana de impacto.

## 6. Integración con HeadlessCombatRuntime y persistencia

El checkpoint de runtime debe persistir la política junto al scheduler y el estado espacial. La creación del runtime debe restaurar ambos en el mismo punto lógico. Los cambios de política y scheduler deben quedar protegidos por la misma regla de mutación externa cuando haya un tick durable pendiente.

Durante avance multi-tick, la política debe observar las transiciones de fin de acción en orden de tick, no solamente el estado final del salto temporal. Si un comando debe comenzar justo cuando termina una acción, debe recibir el tick exacto de finalización definido por el scheduler.

El procesamiento de un tick no debe admitir dos veces una misma selección si el impacto o la fase temporal necesita reintentarse. La política debe participar en el checkpoint/fingerprint del tick o quedar inmutable bajo el mismo journal, de forma que un reintento no duplique inicios ni pierda selecciones.

La compatibilidad con checkpoints previos requiere que la ausencia del nuevo bloque de política se interprete como estado vacío únicamente cuando no existan selecciones de jugador que deban recuperarse. No se debe inferir una cola de comandos del jugador a partir de la cola FIFO histórica del scheduler.

## 7. Estrategia de implementación

1. Añadir pruebas unitarias de la política sin tocar el scheduler: reemplazo de ataque pendiente, capacidad uno, último comando no combativo, caminar independiente, descarte por defensa/desplazamiento/habilidad y COMBAT-010-F.
2. Añadir al scheduler una vía de admisión inmediata que no encole silenciosamente solicitudes del jugador, conservando intacto el camino FIFO actual para los usos internos. La cancelación debe seguir basada exclusivamente en ventanas de `CombatActionExecution`.
3. Integrar el router con la política y la vía de admisión inmediata. Mantener `SubmitBlockInput` como interpretación por frame, conectando su resultado a la política de entrada.
4. Integrar el avance de la política en el ciclo lógico del runtime, procesando cada tick intermedio y los eventos de finalización.
5. Añadir el estado de política al checkpoint y pruebas de restauración, reintentos y compatibilidad de saves.
6. Ejecutar la suite completa, benchmarks y CI antes de considerar la política integrada.

## 8. Pruebas de regresión obligatorias

- Ataque activo + un ataque pendiente + nueva entrada de ataque: el pendiente se reemplaza y nunca se acumulan dos.
- Ataque pendiente que comienza: libera el espacio para el siguiente ataque.
- Ataque activo fuera de cancelación + defensa: el activo termina, la defensa comienza primero y el ataque pendiente desaparece.
- Ataque activo dentro de cancelación + defensa autorizada: se cancela el activo y se vacía el pendiente.
- Habilidad especial admitida: descarta ataque pendiente; al comenzar no puede cancelarse.
- Desplazamiento discreto que comienza: descarta ataque pendiente anterior.
- Movimiento ya iniciado + nueva entrada de ataque: admite concurrencia solo si la combinación está permitida.
- Dos comandos no combativos antes de admisión: solo sobrevive el último.
- Acción no combativa activa + nuevo comando: no interrumpe la activa; conserva solo el último comando para después.
- Caminar + comando discreto: caminar permanece independiente.
- Guardar/restaurar con ataque pendiente y con comando no combativo pendiente: mismo estado observable.
- Avance de varios ticks que termina una acción y admite otra: inicio en el tick exacto y orden determinista.
- Reintento de tick durable: sin doble admisión, pérdida ni duplicación de comandos.
- NPC y solicitudes internas: conservan su comportamiento FIFO existente salvo que una especificación propia indique lo contrario.

## 9. Límites

Este diseño no cambia las fórmulas de daño, defensa, Postura, afinidades, resonancia, ventanas de impacto, animaciones, root motion ni balance. Tampoco fija parámetros espaciales. Las restricciones concretas de escalada, pared, gancho, balanceo y aire siguen siendo validaciones contextuales de movimiento; no deben codificarse como excepciones genéricas en el selector de comandos.

La implementación no se considerará completa hasta que las reglas COMBAT-010-A..F estén cubiertas por pruebas del runtime real y el estado sobreviva a restauración y reintentos.
