# SAVE-01 — política de guardado en límites seguros

**Estado (17 de diciembre de 2026):** la integración modular del runtime headless está implementada y probada en la rama `feature/headless-combat-encounter-restart-v1`, mediante PR #96 (abierta, en borrador y sin fusionar). La persistencia real del mundo y el cutover de cada instalación siguen pendientes.

## 1. Regla del jugador

- No existe guardado recuperable durante un combate.
- Si el proceso termina durante un combate, el siguiente inicio carga el último snapshot seguro confirmado antes del encuentro.
- El encuentro interrumpido se descarta. No se restauran acciones, intenciones, ticks, fases, reloj, ledger/outbox ni estado temporal del encuentro.
- Un combate resuelto puede publicar la supervivencia final del jugador solo después de que el host autorice la finalización.
- Un descanso solo puede guardar cuando el host confirma que el jugador está en un punto seguro y no hay combate ni mutaciones pendientes.

## 2. Composición modular implementada

El constructor modular de `HeadlessCombatRuntime` recibe directorio de guardado, slot, frecuencia de ticks y autoridad de seguridad. Compone:

- `JsonFileSaveTransactionStore`: almacenamiento JSON `.sav` por slot, snapshot completo, escritura atómica y compare-and-swap por revisión.
- `JsonPlayerSaveStateStore`: repositorios player-owned y ciclo de vida del guardado.
- `ModularPlayerCombatRuntimeStore`: coordinación entre dominios durables y estado temporal.
- `InMemoryCombatTemporalStateStore`: estado temporal del encuentro, mantenido solo en memoria.

El snapshot durable contiene exactamente cuatro secciones player-owned:
1. `player.characters`;
2. `player.souls`;
3. `player.energies`;
4. `player.combat-survival` (Vitalidad y Postura del jugador).

Los enemigos no se exportan al `.sav`. Tampoco se exportan reloj del encuentro, scheduler, acciones, intenciones, geometría, ledger/deuda de impactos, recibos/outbox ni checkpoints operativos.

## 3. Ciclo de vida y autorización

`IGameSaveLifecycle` expone `BeginCombat()`, `CompleteCombat()`, `SaveAtRest()` e `IsCombatInProgress`.

- `BeginCombat()` abre la frontera temporal; las mutaciones del encuentro permanecen en memoria.
- `CompleteCombat()` captura la supervivencia final de combatientes asociados a personajes persistidos, exige autorización del host y confirma un único snapshot completo.
- `SaveAtRest()` captura la supervivencia player-owned y confirma solo si no hay combate y la autoridad permite el descanso.
- La autoridad fail-closed comprueba encuentro resuelto, punto de descanso seguro y ausencia de mutaciones pendientes según el tipo de operación.
- `Dispose()` no fuerza commit; una sesión de combate no completada se descarta y permanece autoritativo el último snapshot durable.

El proveedor `IHeadlessPlayerSaveSafetyState` debe exponer hechos reales del mundo. La implementación del contrato y las pruebas con proveedores controlados no significan que ya exista persistencia del mundo.

## 4. Progresión y transacción

`TryCommitPlayerProgression` confirma personaje, wallet, energía cuando existe y proyección de supervivencia mediante un único snapshot `.sav`. Solo se permite fuera de combate y tras autorización de `EvaluateRestSave()`. Un estado temporal esperado obsoleto, un CAS conflictivo o una denegación de seguridad no deben mutar el combatiente temporal.

El runtime modular protege la comprobación del combatiente, el commit durable y la actualización temporal posterior con un gate compartido. La progresión no forma parte de una transacción de encuentro en curso.

## 5. Interrupción y recuperación

La marca de combate activo es estado de sesión en memoria, no un indicador para reanudar. Al abrir una nueva instancia:

- se restauran los cuatro dominios player-owned desde el último `.sav` confirmado;
- se vuelven a registrar los combatientes del jugador desde sus definiciones actuales y se reanexan Vitalidad/Postura guardadas tras validar el perfil de recursos;
- no se restauran enemigos ni estado ejecutable del encuentro;
- los cambios temporales no confirmados del combate interrumpido no sustituyen el snapshot.

La restauración espacial de enemigos participantes a sus posiciones anteriores al encuentro es una regla futura del sistema persistente del mundo, no una capacidad actual del guardado del jugador.

## 6. Compatibilidad legacy e importación

Los constructores JSON y SQLite heredados siguen disponibles como rutas de compatibilidad. El runtime modular no realiza dual-write.

`LegacyPlayerSaveImporter` importa explícitamente JSON o SQLite a un slot modular nuevo. Valida el origen, adquiere un lease exclusivo para impedir importación concurrente con el runtime legacy, elimina del resultado los dominios temporales/no player-owned y confirma un único snapshot. La fuente se conserva intacta. La importación no es automática y no sobrescribe un destino existente.

La matriz estructural de schemas legacy v1–v9 usa fixtures generados a partir de las formas históricas; no sustituye la validación con archivos reales archivados de cada versión. El cutover de una instalación requiere respaldo, importación explícita y verificación.

## 7. Límites que permanecen

- El host debe proporcionar hechos autoritativos reales mediante `IHeadlessPlayerSaveSafetyState`.
- No existe todavía persistencia integral del mundo, posiciones de enemigos ni rollback espacial real.
- No se ha validado el cutover con archivos reales archivados de todas las versiones legacy.
- La compatibilidad legacy se mantiene; no debe eliminarse hasta completar el cutover por instalación.
- El snapshot no incluye inventario, equipo, habilidades, efectos, heridas, compañeros, misiones ni reputación.

## 8. Criterio de aceptación

La cobertura debe demostrar guardado seguro, denegación fail-closed, interrupción sin reanudación, captura al resolver combate, restauración conjunta de los cuatro dominios, exclusión de enemigos/estado operativo, conflictos CAS y migración explícita sin alterar el origen. La cobertura de mundo y rollback espacial se añadirá cuando exista el sistema persistente del mundo.
