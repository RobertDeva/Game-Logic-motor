# SAVE-01 — política de guardado en límites seguros

**Estado:** frontera técnica parcial implementada; SAVE-01 no se declara completo.

## 1. Regla del jugador

- No existe guardado recuperable durante un combate.
- Si el proceso termina durante un combate, el siguiente inicio carga el último snapshot seguro confirmado antes del encuentro.
- El encuentro interrumpido se descarta. No se restauran acciones, intenciones pendientes, ticks pendientes, fases, postura ni reloj de ejecución del encuentro.
- El guardado vuelve a estar disponible después de que el host confirme que el encuentro terminó y que el jugador/mundo está en un estado seguro, o cuando el jugador activa un punto de descanso autorizado.

## 2. Frontera técnica actual

IGameSaveLifecycle expone BeginCombat(), CompleteCombat(), SaveAtRest() e IsCombatInProgress.

HeadlessCombatRuntime inicia la frontera antes de avanzar una simulación de combate y antes de escribir el primer checkpoint causado por una acción programada. El almacén mantiene las mutaciones en memoria mientras el combate está activo; el método de persistencia no escribe el documento durable en ese periodo. Por tanto, la copia durable permanece en el último estado anterior al combate. La frontera obtiene además un bloqueo exclusivo del slot mediante el sistema operativo.

CompleteCombat() rechaza ticks/impactos/fases temporales pendientes y acciones activas o en cola. Estas comprobaciones son guardas técnicas necesarias, pero no demuestran por sí solas que el encuentro haya terminado ni que el mundo sea seguro. El host solo puede llamar a esta operación después de recibir esa confirmación de los contratos autoritativos del encuentro y del mundo.

SaveAtRest() rechaza cualquier intento mientras la frontera de combate esté activa. Tanto SaveAtRest() como CompleteCombat() requieren una decisión explícita de IPlayerSaveSafetyAuthority. Si no existe proveedor o este deniega la transición, no se escribe el snapshot y el combate permanece activo. Dispose() descarta una sesión sin completar, libera el bloqueo sin confirmar las mutaciones del encuentro y conserva el último snapshot seguro.

**Límite importante:** el runtime todavía utiliza JsonCombatTemporalStateStore, cuyo documento heredado también contiene estado temporal de combatientes, ledger de impactos y metadatos operativos. Aunque el checkpoint operativo no se rehidrata como ejecución, el constructor todavía carga registros temporales de combatientes y ledger desde ese documento. La separación completa con el futuro snapshot player-owned aún no está implementada.

## 3. Interrupción y recuperación

La marca de combate activo es estado de sesión en memoria, no un indicador persistente que pueda usarse para reanudar el combate. Mientras está activa, las mutaciones no sustituyen el último snapshot durable.

Los checkpoints de combate no son una ruta de continuación del jugador. Los registros operativos o diagnósticos pueden servir para auditoría, pero nunca para reconstruir o continuar el encuentro interrumpido.

## 4. Regla futura para la posición de enemigos

El mundo persistente de Mythical Exodus todavía no está desarrollado. Por tanto, la siguiente regla queda documentada como requisito futuro y no como funcionalidad implementada:

- Si una sesión se interrumpe durante un combate, los enemigos que participaron en ese encuentro vuelven a las posiciones que ocupaban inmediatamente antes de que comenzara.
- No se reinician indiscriminadamente todos los enemigos del mundo.
- Se conservan los cambios del mundo confirmados antes del encuentro y las consecuencias persistentes de combates completados.
- La restauración de posiciones será responsabilidad del futuro sistema persistente del mundo. No se añadirán posiciones de enemigos al guardado del jugador para simular un sistema de mundo que todavía no existe.

Esta regla describe la reversión de los cambios no confirmados del encuentro, no la reanudación de la batalla.

## 5. Alcance actual del snapshot modular

Los codecs player-owned existentes cubren actualmente:
- player.characters;
- player.souls;
- player.energies.

El estado de supervivencia del jugador durante el combate (por ejemplo, vitalidad que deba persistir entre sesiones) todavía necesita un contrato explícito separado del estado temporal de enemigos. No se debe resolver copiando todos los combatientes al guardado del jugador.

Los codecs exploratorios CombatantSaveSectionCodec y CombatImpactLedgerSaveSectionCodec no forman parte del contrato objetivo del .sav del jugador y no deben registrarse en sus exportadores ni en su loader.

## 6. Límites pendientes antes de completar SAVE-01

1. Implementar y conectar las fuentes autoritativas del ciclo de vida del encuentro y del estado seguro del jugador/mundo.
2. Definir la persistencia de los recursos de supervivencia del jugador sin incluir estado temporal de enemigos.
3. Redirigir todas las mutaciones persistentes de personaje, wallet y energía a una única frontera de guardado del jugador.
4. Conectar el repositorio .sav al host mediante un snapshot completo de dominios player-owned.
5. Separar el estado operativo/temporal del documento heredado sin perder progreso legítimo del jugador.
6. Definir la migración de documentos heredados y probar que ningún estado de encuentro interrumpido se restaura.
7. Cuando se desarrolle el mundo, implementar y probar la restauración de enemigos participantes a sus posiciones previas al encuentro, preservando el resto del mundo.

## 7. Criterio de aceptación

Una prueba debe comenzar desde un snapshot seguro conocido, avanzar un encuentro y forzar una interrupción sin llamar a CompleteCombat(). Al abrir una nueva instancia, todos los datos recuperables del jugador deben coincidir con el snapshot previo al combate y no debe existir estado que permita reanudar el encuentro.

Cuando exista el sistema de mundo, otra prueba deberá verificar que los enemigos participantes vuelven a sus posiciones previas al encuentro y que los enemigos no participantes y los cambios persistentes anteriores permanecen intactos.

Una prueba de finalización normal debe confirmar el encuentro, resolver sus consecuencias persistentes a través del propietario correspondiente y solo entonces confirmar el snapshot seguro del jugador.


## Implementación parcial — estado temporal player-owned

El runtime headless de producción abre ahora el almacén heredado con la política explícita `playerOnlyPersistence`. Bajo esa política:
- solo se guardan/restauran registros temporales cuyo identificador pertenece a un `PlayerCharacter` persistido;
- los registros temporales de enemigos/NPC heredados se descartan al abrir la sesión y quedan excluidos de escrituras posteriores;
- el ledger local del encuentro, el outbox pendiente y el checkpoint operativo no se restauran ni exportan;
- los valores temporales de combate del propio jugador siguen dentro del mismo documento atómico heredado para no romper la transacción existente entre personaje, Almas, energías y estado temporal del jugador;
- no se permite completar un combate con entregas de impactos pendientes.

Esto no equivale todavía al corte modular .sav: la persistencia de supervivencia del jugador necesita su sección/contrato player-owned y la migración modular sigue pendiente. Tampoco implementa todavía la restauración espacial de enemigos, porque el sistema de mundo aún no existe.
