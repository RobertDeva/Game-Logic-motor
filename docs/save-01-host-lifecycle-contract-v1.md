# SAVE-01 — contrato del host y estado de integración

**Estado:** la ruta modular de persistencia del jugador está implementada en el runtime headless y validada por pruebas de restauración, concurrencia y CI. Incluye exclusión de sesión entre procesos durante combate, CAS para commits, importación de destino vacío y protección de perfiles frente a escrituras públicas no transaccionales. La integración de hechos autoritativos del mundo real sigue dependiendo del adaptador de mundo que aún debe proporcionar el juego. Los constructores JSON/SQLite legacy permanecen disponibles como rutas de compatibilidad.

Este documento distingue el código existente, las responsabilidades que el host debe suministrar y las capacidades del mundo que todavía no existen.

## 1. Dos rutas de runtime distintas

### 1.1 Ruta modular `.sav`

El constructor modular de `HeadlessCombatRuntime` y `CreateModularWithWorldSafety` componen:

- `JsonPlayerSaveStateStore`: fuente durable de los dominios del jugador.
- `ModularPlayerCombatRuntimeStore`: fachada que combina los repositorios del jugador con estado temporal de combate en memoria.
- `InMemoryCombatTemporalStateStore`: estado de ejecución del encuentro, incluyendo combatientes registrados, deuda/impacto y datos temporales.
- `IPlayerSaveSafetyAuthority`: autorización obligatoria para los límites de guardado.

El snapshot modular contiene cuatro secciones player-owned: personajes, carteras de Almas, estados de energía y supervivencia de combate (Vitalidad/Postura). Se confirma como snapshot completo mediante revisión/CAS. No incluye enemigos, scheduler, acciones, geometría, intenciones, reloj de simulación, ledger/outbox de impactos ni checkpoints operativos.

En un límite seguro, la fachada proyecta únicamente combatientes cuyo identificador corresponde a un personaje persistido. Los enemigos nunca se exportan al `.sav`. Al abrir un runtime nuevo, los dominios del jugador se restauran desde el snapshot y el encuentro empieza sin rehidratar la ejecución anterior.

### 1.2 Rutas legacy JSON/SQLite

Los constructores legacy siguen disponibles para compatibilidad con instalaciones y datos anteriores. Sus documentos históricos pueden contener personajes, carteras, energías y datos temporales/operativos del combate. No son el contrato del nuevo `.sav`.

La importación hacia el formato modular se realiza explícitamente mediante `LegacyPlayerSaveImporter`, con bloqueo de la fuente, validación y un único commit al destino. El destino debe estar vacío tanto al abrir la sesión como en el commit final: la revisión esperada ausente/CAS impide que una creación concurrente del slot sea sobrescrita. No hay dual-write entre legacy y modular. La fuente original no se modifica. Mantener estos constructores permite rollback mientras cada instalación realiza backup, importación y aceptación.

## 2. Ciclo de vida y autorización

### 2.1 Contratos presentes

- `IPlayerSaveSafetyAuthority` define las decisiones para guardar al completar combate y al descansar.
- `IHeadlessPlayerSaveSafetyState` exige al adaptador del host datos sobre encuentro resuelto, punto de descanso seguro, mutaciones pendientes y razón de inseguridad.
- `HeadlessPlayerSaveSafetyAuthority` aplica una política fail-closed: descanso exige no estar en combate, punto seguro, encuentro resuelto y ninguna mutación pendiente; completar combate exige resultado resuelto y ninguna mutación pendiente.
- `CreateModularWithWorldSafety` conecta la autoridad al estado del runtime y al proveedor de hechos del mundo antes de devolver la instancia.

El scheduler vacío, la ausencia de acciones activas o el conjunto de combatientes temporales no se consideran evidencia suficiente de que el mundo esté seguro.

### 2.2 Responsabilidad pendiente del host/mundo

El repositorio actual contiene el contrato y la autoridad headless, pero no una simulación persistente completa del mundo que pueda proporcionar por sí sola la verdad sobre zonas seguras, encuentros y mutaciones globales. La implementación de `IHeadlessPlayerSaveSafetyState` debe conectarse a la fuente autoritativa real del host cuando esa capa exista.

Las pruebas actuales usan proveedores controlados de estado seguro/no seguro. Verifican el comportamiento de la autoridad y la conexión del runtime, pero no demuestran que ya exista un mundo persistente ni una política espacial completa.

## 3. Atomicidad y recuperación

- `SaveAtRest` y `CompleteCombat` capturan la supervivencia del jugador y delegan la confirmación al store modular.
- El store valida que wallets, energías y supervivencia pertenezcan a personajes persistidos.
- La escritura publica las cuatro secciones del snapshot mediante una única transacción con revisión esperada.
- Un conflicto CAS impide sobrescribir una revisión más reciente.
- Las mutaciones realizadas durante el encuentro permanecen en memoria; no sustituyen el snapshot durable hasta un límite autorizado.
- Al interrumpirse el proceso, el siguiente runtime carga el último snapshot confirmado. No restaura el combate interrumpido.
- El checkpoint operativo de la composición modular es volátil y no se convierte en una fuente de reanudación.
- Todas las operaciones de repositorio player-owned expuestas por `ModularPlayerCombatRuntimeStore` comparten un único gate con los límites de lifecycle y la transacción de progresión. Esto serializa lecturas/escrituras/actualizaciones/borrados de personajes, wallets, energías y supervivencia respecto a `SaveAtRest`, `CompleteCombat` y `TryCommitPlayerProgression`.
- `JsonFileSaveTransactionStore` y `JsonPlayerSaveStateStore` comparten un bloqueo exclusivo por slot durante todo el encuentro. Los commits ordinarios utilizan el mismo archivo de bloqueo; otra instancia/proceso no puede iniciar un segundo combate ni guardar mientras el propietario mantiene la sesión. `Dispose` libera el lease de una sesión interrumpida sin confirmar sus mutaciones volátiles.
- La transacción de subida de atributo preserva clase, baseline y ciclo de vida; aumenta exactamente un atributo; exige un débito de Almas con revisión incrementada; y valida los snapshots esperados antes de publicar el `.sav`.
- En la fachada modular, eliminar un personaje elimina también sus registros asociados de Almas, energía y supervivencia para no dejar referencias huérfanas. La eliminación se rechaza (`false`) si el personaje aún está registrado en el runtime temporal de combate.
- El host headless rechaza registrar o reanexar un combatiente con rol Enemy/Boss si su EntityId ya pertenece a un PlayerCharacter guardado. Esto evita que la proyección de supervivencia identifique erróneamente el estado temporal de un enemigo como propiedad del jugador.
- La sobrecarga headless de registro temporal de bajo nivel que no recibe rol también rechaza IDs de PlayerCharacter guardados. Para registrar el estado de ese jugador debe usarse la sobrecarga con `CombatantRole.Player`; así ninguna ruta pública sin rol puede eludir la exclusividad de identidad.
- Al registrar o reanexar supervivencia player-owned, el perfil de Postura debe coincidir tanto en identificador de recurso como en máximo con la definición autoritativa. La proyección de estadísticas derivadas se calcula primero sin mutar la caché y solo se publica después de una operación aceptada.
- En el runtime modular, la fachada pública `PlayerCharacters.Save` no puede reclamar identidades ya registradas por Enemy/Boss o por un registro temporal sin rol. Para identidades nuevas solo admite el baseline aprobado de nivel 1; los cambios de un personaje persistido (clase, baseline, atributos o ciclo de vida) se rechazan incluso cuando no está registrado en combate. Las subidas de atributos deben pasar por la transacción atómica de progresión, que sincroniza personaje, Almas, energías y estado temporal. La compatibilidad de escrituras de la ruta legacy se mantiene separada.
- `PlayerCharacters.Delete` devuelve `false` mientras exista estado temporal registrado con ese ID, tanto en la ruta legacy como en la modular. La identidad no puede eliminarse mientras el combate aún depende de ella.

La persistencia espacial de enemigos y la reversión de sus posiciones a la entrada del encuentro pertenecen al futuro sistema de mundo. Esa regla está especificada en `world-enemy-reset-after-interrupted-session-v1.md`, pero no está implementada porque todavía no existe el repositorio persistente de posiciones/estados del mundo.

## 4. Pruebas de aceptación disponibles

La suite cubre, entre otros:

1. Guardado seguro de supervivencia del jugador y reanexión después de reiniciar.
2. Exclusión de enemigos del snapshot modular.
3. Descarte de cambios volátiles de Vitalidad/Postura al interrumpir un encuentro.
4. Commit de supervivencia final al resolver el combate.
5. Restauración conjunta de personaje, Almas, energías y supervivencia tras reiniciar.
6. Rechazo de estados huérfanos que no pertenecen a un personaje.
7. Rechazo de escrituras durante combate y conservación de la revisión durable anterior.
8. Protección CAS contra sesiones obsoletas.
9. Validación de autorización del host para combate resuelto, descanso seguro y mutaciones pendientes.
10. Importación legacy con bloqueo de fuente, validación de esquemas y preservación del origen.
11. Serialización de mutaciones de repositorio frente a snapshots de descanso mediante gate compartido.
12. Exclusión del slot entre dos runtimes durante combate, bloqueo de commits concurrentes y liberación del lease al descartar una sesión interrumpida.
13. Rechazo de importación cuando el destino ya existe o se crea entre la comprobación inicial y el commit.
14. Rechazo de cambios de perfil a través de `PlayerCharacters.Save` en el runtime modular.
15. Rechazo de transiciones de progresión que cambien clase/baseline o no representen un único punto de atributo y un débito de Almas.

Estas pruebas verifican la implementación modular y sus contratos. No sustituyen pruebas con archivos legacy reales de cada versión ni pruebas de integración contra una futura simulación persistente del mundo.

## 5. Criterios restantes antes del cutover definitivo

- Conectar `IHeadlessPlayerSaveSafetyState` a la implementación autoritativa del mundo, no a un proveedor de pruebas.
- Ejecutar aceptación de migración con saves legacy reales representativos, cuando estén disponibles.
- Completar backup, importación y verificación por instalación antes de retirar cualquier ruta legacy.
- Cuando exista persistencia de mundo, probar que un encuentro interrumpido revierte únicamente los enemigos participantes a sus posiciones previas y conserva consecuencias confirmadas anteriores.
- Mantener separadas las secciones player-owned, el estado temporal del encuentro y la futura persistencia del mundo.

**Conclusión:** la ruta modular de guardado/restauración del jugador y el aislamiento del estado temporal del encuentro están implementados y cubiertos por pruebas. Lo que sigue pendiente no es volver a implementar esa separación, sino integrar el proveedor autoritativo del mundo, validar migraciones con datos legacy reales y realizar el cutover de cada instalación de forma controlada. No fusionar ni eliminar compatibilidad legacy como parte de esta fase sin autorización explícita.


## Estado actual de las fronteras de confianza de Almas y energías

Esta sección sustituye la evaluación inicial de la frontera pública, que quedó parcialmente corregida en el código posterior.

### Energías

- `HeadlessCombatRuntime.PlayerEnergies` es ahora un lector (`IPlayerEnergyStateReader`) respaldado por una fachada privada. No expone el repositorio mutable.
- El runtime publica comandos de gasto, restauración en descanso y desbloqueo de especialización. El servicio interno aplica CAS por revisión.
- Descanso y desbloqueo consultan `IPlayerEnergyMutationAuthority`; no aceptan booleanos de autorización aportados por el consumidor. Sin autoridad inyectada, las operaciones fallan de forma cerrada.
- La interfaz de autoridad existe, pero el adaptador debe consultar el punto de descanso real y la finalización real de la misión. Los tests actuales usan proveedores controlados y no demuestran que esas mecánicas del mundo ya estén integradas.
- El valor inicial de energía que recibe `UnlockPlayerSpecialization` sigue siendo un dato suministrado por el host; el host debe calcularlo con reglas confiables. La interfaz de autoridad actual solo decide autorización, no emite ese valor.
- El bootstrap del personaje ya existe mediante HeadlessCombatRuntime.CreatePlayerCharacter: personaje, wallet inicial y seis pools energéticos se crean y persisten en un único snapshot modular. El saldo inicial de Almas es obligatorio y lo proporciona el host; no se fija una cifra por defecto. Aura/Maná/Prana parten llenos y los tres pools superiores bloqueados y vacíos, conforme a PlayerEnergyState.Create.
- La restauración desde consumible permanece interna hasta que pueda coordinarse atómicamente con el inventario. Los máximos continúan siendo propiedad de la transacción de progresión.
- La creación atómica solo está disponible en el backend modular; las rutas legacy rechazan el comando. Las partidas antiguas sin estado energético todavía necesitan una política explícita de bootstrap/migración.

### Almas

- `HeadlessCombatRuntime.SoulWallets` también expone una interfaz de solo lectura.
- Los débitos de progresión se coordinan en la transacción atómica de atributos.
- Los créditos se realizan mediante `CreditSoulReward`, que exige una autoridad de recompensas y un almacenamiento modular capaz de persistir el recibo junto a la wallet. Los runtimes legacy rechazan esta operación.
- `ISoulRewardAuthority` es todavía un contrato para el host: debe autenticar el acontecimiento real y producir un ID canónico. No existe aún una implementación conectada a todos los subsistemas de recompensa del juego.

### Regla operativa

Las fachadas públicas no deben entregarse a scripts, mods ni consumidores no confiables. Las implementaciones de autoridad y los repositorios mutables pertenecen a la composición de confianza del host. La ausencia de adaptadores reales de mundo/misiones, de operaciones de inventario/recompensas aún no existentes y de una política para partidas antiguas sin energía limita la integración completa del juego, pero no reabre el alcance implementado de SAVE-01. Las autoridades deben permanecer fail-closed hasta conectarse a hechos reales.


## Criterio de cierre del alcance implementado SAVE-01

El alcance de guardado modular descrito en este contrato se considera implementado en la rama PR #96: snapshot player-owned, aislamiento del estado temporal de encuentros, límites de guardado seguro, transacciones de progresión/recompensa/bootstrap, importador legacy explícito y sus pruebas. Las limitaciones de integración que siguen no invalidan ese cierre de alcance.

Los adaptadores reales de mundo y misiones, la autoridad de recompensas conectada a los productores reales, los consumibles coordinados con inventario, la persistencia espacial del mundo y la política para partidas legacy sin energía se incorporarán cuando existan esos sistemas y se definan sus contratos. No se deben simular ahora con autoridades permisivas, cantidades arbitrarias ni interfaces de inventario inexistentes.

La importación/cutover de instalaciones con archivos reales continúa siendo una operación de despliegue separada: requiere backup, ensayo y aceptación por instalación. El cierre de implementación no retira los constructores legacy ni autoriza borrar o sobrescribir las fuentes.

Por tanto, cualquier referencia anterior a que SAVE-01 no podía cerrarse hasta integrar esos sistemas debe leerse como una lista de dependencias futuras, no como un bloqueo del alcance de guardado ya implementado. La autoridad concreta del host debe seguir siendo fail-closed hasta que se conecte a hechos reales.
