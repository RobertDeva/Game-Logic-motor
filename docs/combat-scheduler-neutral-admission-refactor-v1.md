# Separación de admisión, ejecución y persistencia del combate

**Estado (29 de diciembre de 2026):** implementación integrada en main mediante la cadena #88/#89/#91/#92/#94/#95; CI posterior al merge completa correctamente.  
**Rama:** `refactor/combat-scheduler-neutral-admission-v1`  
**Base:** `feature/combat-player-input-admission-v1` en `030217e1ed38abfd9f3bc6df04f82babc0fe33b0`.

## 1. Responsabilidades definitivas

La arquitectura separa cuatro responsabilidades:

1. **Entrada:** normaliza y valida la intención recibida.
2. **Política de admisión por actor:** decide aceptar, reemplazar, descartar, conservar o volver a intentar una intención.
3. **Scheduler del encuentro:** comparte el reloj lógico, inicia las acciones admitidas, aplica compatibilidad/cancelación y avanza únicamente ejecuciones activas.
4. **Persistencia del runtime:** guarda en un mismo checkpoint el scheduler y los estados pendientes de las políticas que los poseen.

El scheduler no es una cola de comandos ni decide qué debe hacer un jugador, NPC o enemigo cuando una acción no puede comenzar.

## 2. Scheduler de ejecución

`CombatEncounterActionScheduler` conserva por combatiente:

- Rol y estado activo/inactivo.
- Ejecuciones de acciones actualmente activas.

El scheduler mantiene un único reloj para el encuentro. No crea un reloj ni scheduler independiente por actor.

### API y comportamiento

- `TryScheduleImmediately` intenta admitir una acción y devuelve `Started`, `StartedConcurrently`, `Replaced`, `Deferred` o `Rejected`.
- `Deferred` significa que el scheduler no retuvo la intención.
- `AdvanceTo` solo avanza las ejecuciones activas y elimina las completadas/canceladas. Nunca inicia una solicitud anterior.
- `TryStartRetainedAction` permite que una política externa reintente una intención que ella misma conserva, manteniendo el ID reservado por el scheduler.
- La API heredada `Schedule`, `GetPendingActionCount` y `HasActiveOrPendingAction` fue retirada. Los consumidores deben usar `TryScheduleImmediately`, consultar acciones activas o conservar sus propias intenciones en una política externa.

El DTO `CombatEncounterActionSchedulerState` conserva el campo serializado `PendingActions` únicamente como campo de compatibilidad con checkpoints anteriores. Las capturas nuevas lo omiten mediante serialización condicional. `RestoreState` rechaza un snapshot que todavía incluya pendientes: el host debe migrarlos primero a una política explícita.

## 3. Políticas externas implementadas

### 3.1 Jugador — COMBAT-010

`PlayerCombatActionAdmissionPolicy` es independiente del scheduler y mantiene estado separado por combatiente jugador:

- Un único ataque pendiente; un nuevo ataque sustituye al pendiente anterior.
- Un único comando no ofensivo pendiente, global por actor; el comando no ofensivo más reciente sustituye al anterior.
- Los comandos no ofensivos pendientes tienen prioridad sobre el ataque pendiente.
- Al comenzar una habilidad especial/arte de combate, se descarta el ataque pendiente.
- Al comenzar una acción defensiva o un desplazamiento discreto, se descarta el ataque pendiente.
- Un ataque recibido antes de que comience el desplazamiento no se ejecuta automáticamente durante ese movimiento. Los desplazamientos discretos se representan mediante `Dodge`, `Jump`, `Run` o `Traversal`; el gancho usa `HookTraversal` y el perfil `IsHookCompatible`.
- Una nueva entrada de ataque recibida después de que el movimiento compatible ya comenzó puede admitirse concurrentemente según el perfil de compatibilidad.
- Si una defensa llega cuando el ataque activo ya salió de su ventana válida de cancelación, la defensa queda como siguiente comando prioritario y el ataque pendiente se descarta (COMBAT-010-F).
- Si una acción cancela válidamente el ataque activo, también se descarta el ataque pendiente.
- Una acción no ofensiva ya iniciada no se cancela ni reemplaza.

La política se expone desde `HeadlessCombatRuntime.PlayerActions`. `ActionInputs` sigue siendo el router de bajo nivel, no el selector de comandos del jugador. Los adaptadores de jugador deben enviar sus comandos discretos por `PlayerActions`.

La política persiste `PendingAttack` y `PendingCommand` por combatiente. El scheduler y la política publican un único cambio de checkpoint después de cada transición conjunta; así no se guarda una acción iniciada junto con una copia obsoleta del mismo comando pendiente.

Caminar continúa fuera de este mecanismo: es entrada direccional continua y no ocupa ninguna plaza de comandos discretos.

### 3.2 Checkpoints heredados — compatibilidad de migración

`LegacyQueuedCombatActionCompatibilityPolicy` no es una política general para nuevos actores ni para nuevas entradas. Solo recibe comandos que ya estaban guardados en FIFO por versiones anteriores del scheduler.

- Conserva el orden antiguo por combatiente.
- Conserva los IDs de instancia ya reservados.
- Reintenta las solicitudes desde el host después de avanzar el scheduler.
- Mantiene pendientes los intentos que siguen diferidos.
- Elimina una solicitud cuando se admite o se rechaza conforme al comportamiento anterior.
- Al desactivar un combatiente, elimina sus pendientes heredados, igual que hacía el scheduler antiguo.

No se envían comandos nuevos a esta política. No se define aquí una política de IA para NPC o enemigos.

## 4. Persistencia y migración de checkpoints

El documento general de guardado continúa en esquema 9. El checkpoint interno del runtime ahora tiene su propia versión, independiente del esquema del documento.

### Esquema 1 — formato anterior

Los checkpoints anteriores no tenían `SchemaVersion` y podían incluir:

`Scheduler.PendingActions`

Al abrirlos, `HeadlessCombatRuntime`:

1. Los interpreta como checkpoint interno versión 1.
2. Valida IDs, secuencia, identidad del combatiente y ausencia de colisiones con acciones activas.
3. Extrae las acciones pendientes del snapshot del scheduler.
4. Las restaura en `LegacyQueuedCombatActionCompatibilityPolicy`.
5. Restaura el scheduler con `PendingActions` vacío.
6. Continúa la ejecución heredada mediante la política externa.

No se descartan silenciosamente acciones guardadas ni se cambia su ID.

### Esquema 2 — formato actual

Los checkpoints nuevos guardan:

- `SchemaVersion = 2`.
- Snapshot del scheduler con reloj, combatientes y acciones activas; el campo heredado `Scheduler.PendingActions` se omite.
- `LegacyQueuedActions`: estado de migración heredada, normalmente vacío después de drenar una partida antigua.
- `PlayerActionAdmission`: ataques y comandos no ofensivos pendientes de COMBAT-010.
- Snapshots espaciales, ledger de impactos, rearme de contactos, manifiesto de assets y journal del tick.

El scheduler y las políticas se capturan en el mismo documento y transacción. Las transiciones de una política se agrupan con los cambios del scheduler para impedir checkpoints intermedios incoherentes.

Un checkpoint de versión futura desconocida falla de forma explícita. Un checkpoint versión 2 que intente volver a guardar pendientes dentro del scheduler también falla de forma explícita.

## 5. Pruebas de regresión añadidas/actualizadas

- `AdvanceTo` no inicia acciones diferidas.
- El estado capturado del scheduler no contiene pendientes.
- Las acciones activas se restauran sin política de cola interna.
- La política de jugador conserva un solo ataque pendiente y aplica sustitución por el más reciente.
- El estado de COMBAT-010 sobrevive a captura/restauración de la política.
- COMBAT-010-F descarta el ataque pendiente cuando llega una defensa fuera de la ventana de cancelación.
- Una habilidad especial pendiente tiene prioridad y descarta el ataque al comenzar.
- Los pendientes de jugador sobreviven a un reinicio real de `HeadlessCombatRuntime`.
- Los checkpoints heredados con `Scheduler.PendingActions` migran a la política de compatibilidad y conservan IDs/orden.
- El checkpoint migrado se vuelve a guardar en esquema 2, con las dos colecciones de pendientes del scheduler vacías.
- Las reglas de cancelación, concurrencia, geometría y tiempo no se rebalancean.

## 6. Límites explícitos

- No se crea una política de IA para NPC/enemigos sin una decisión de comportamiento aprobada.
- La FIFO heredada solo existe como puente de migración para partidas antiguas.
- La API ambigua de planificación y las consultas de pendientes del scheduler fueron retiradas; el DTO conserva únicamente el campo wire heredado necesario para migrar saves.
- Esta refactorización no declara completo el combate jugable ni añade locomoción libre, navegación o nuevas reglas de movimiento.
- No se modifica COMBAT-010-A..F.

## 7. Validación

CI #1023 terminó correctamente sobre el código final de esta revisión:

- Restore y compilación de toda la solución en .NET 8 Release: correctos.
- Suite completa de pruebas: correcta.
- BenchmarkDotNet: 12 benchmarks ejecutados correctamente.
- Reporte de rendimiento subido como artefacto: https://github.com/RobertDeva/Game-Logic-motor/actions/runs/49538773624/artifacts/16879366540.
