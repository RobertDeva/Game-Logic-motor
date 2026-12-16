# SAVE-01 — política de guardado en límites seguros

**Estado:** frontera técnica parcial implementada; SAVE-01 no se declara completo.

## 1. Regla del jugador

- No existe guardado recuperable durante un combate.
- Si el proceso termina durante un combate, el siguiente inicio carga el último snapshot seguro confirmado antes del encuentro.
- El encuentro interrumpido se descarta. No se restauran acciones, intenciones pendientes, posiciones de combate, ticks pendientes, fases, postura ni reloj del encuentro.
- El guardado vuelve a estar disponible después de que el host confirme que el encuentro terminó y que el jugador/mundo está en un estado seguro, o cuando el jugador activa un punto de descanso autorizado.

## 2. Frontera técnica actual

`IGameSaveLifecycle` expone `BeginCombat()`, `CompleteCombat()`, `SaveAtRest()` e `IsCombatInProgress`.

`HeadlessCombatRuntime` inicia la frontera antes de avanzar una simulación de combate y antes de escribir el primer checkpoint causado por una acción programada. El almacén mantiene las mutaciones en memoria mientras el combate está activo; el método de persistencia no escribe el documento durable en ese periodo. Por tanto, la copia durable permanece en el último estado anterior al combate. La frontera obtiene además un bloqueo exclusivo del slot mediante el sistema operativo: otras instancias/procesos no pueden confirmar escrituras en ese mismo archivo o slot hasta que el encuentro se complete o el runtime se descarte.

`CompleteCombat()` rechaza ticks/impactos/fases temporales pendientes y acciones activas o en cola. Estas comprobaciones son guardas técnicas necesarias, pero **no demuestran por sí solas que el encuentro haya terminado ni que el mundo sea seguro**. El host solo puede llamar a esta operación después de recibir esa confirmación de los contratos autoritativos del encuentro y del mundo.

`SaveAtRest()` rechaza cualquier intento mientras la frontera de combate esté activa. Tanto `SaveAtRest()` como `CompleteCombat()` requieren además una decisión explícita de `IPlayerSaveSafetyAuthority`, que debe proceder del host propietario del encuentro y del estado seguro del mundo. Si no existe proveedor o este deniega la transición, no se escribe el snapshot y el combate permanece activo. `Dispose()` descarta una sesión sin completar, libera el bloqueo sin escribir las mutaciones del encuentro y conserva el último snapshot seguro. Los documentos JSON llevan una revisión monotónica persistida y las escrituras usan compare-and-swap, por lo que una instancia antigua tampoco puede sobrescribir el snapshot final después de que se libere el bloqueo.

## 3. Interrupción y recuperación

La marca de combate activo es estado de sesión en memoria, no un indicador persistente que pueda usarse para reanudar el combate. Mientras está activa, las mutaciones no sustituyen el último snapshot durable. Una nueva instancia lee ese snapshot anterior.

Los checkpoints de combate no son una ruta de continuación del jugador. Los registros operativos o diagnósticos que se mantengan separados pueden servir para auditoría, pero nunca para reconstruir o continuar el encuentro interrumpido.

Esta regla no elimina la idempotencia dentro de una sesión ni la entrega ordenada de eventos ya comprometidos. Sin embargo, los efectos de combate no confirmados en un snapshot seguro no se convierten en progreso recuperable tras una interrupción.

## 4. Límites pendientes antes de completar SAVE-01

1. Implementar contratos autoritativos para el ciclo de vida del encuentro y el estado seguro del jugador/mundo; no inferirlos del scheduler ni del store temporal.
2. Redirigir todas las escrituras persistentes de personaje, wallet y energía a una única frontera de guardado del jugador.
3. Conectar `JsonFileSaveTransactionStore` al host y redirigir las secciones persistentes de personaje, wallet y energía mediante una transacción completa de `MythicalExodus.SaveSystem`.
4. Completar la separación física del snapshot `.sav` frente a los registros operativos y diagnósticos, conectando todas las rutas de exportación/importación al adaptador independiente.
5. Definir la migración de documentos heredados que pudieron haber sido sobrescritos durante combates en versiones anteriores.
6. Completar pruebas de interrupción en cada fase, autorización del host, rechazo en estados no seguros, conflictos de revisión y ausencia de cualquier ruta que restaure el encuentro interrumpido.

## 5. Criterio de aceptación

Una prueba debe comenzar desde un snapshot seguro conocido, avanzar un encuentro y forzar una interrupción sin llamar a `CompleteCombat()`. Al abrir una nueva instancia, todos los datos recuperables del jugador deben coincidir con el snapshot previo al combate, y no debe existir estado de encuentro que permita reanudarlo.

Otra prueba debe completar el encuentro mediante autorización del host, confirmar el snapshot final atómicamente y demostrar que la siguiente instancia carga ese resultado final.

La política no afirma que el snapshot actual incluya el mundo completo, inventario, equipo, habilidades, misiones, reputación o estado espacial de mundo.
