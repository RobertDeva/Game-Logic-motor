# Integración temporal del combate — Mythical Exodus

**Alcance actualizado (17 de diciembre de 2026):** este documento describe el runtime temporal y los constructores legacy JSON/SQLite, que conservan su propio checkpoint y agregado operativo. La ruta modular SAVE-01 integrada en main usa `.sav` para los cuatro dominios principales player-owned y una sección adicional opcional de recibos y un almacén temporal en memoria para el encuentro; no debe interpretarse este documento legacy como el contrato del nuevo `.sav`.

## 1. Composición del host

HeadlessCombatRuntime compone el reloj lógico, cálculo, resolución central de impactos, coordinador temporal, paso de simulación, registro autoritativo de combatientes, scheduler y servicios espaciales. Todos los participantes de un runtime comparten el estado temporal y el reloj lógico del host.

En la ruta legacy descrita aquí, la persistencia puede abrirse mediante SQLite con database path y slot ID. El constructor JSON permanece disponible para compatibilidad y escenarios heredados. La ruta modular nueva se describe en `save-01-modular-runtime-migration-v1.md`. El llamador suministra una frecuencia positiva de ticks por segundo; las reglas no consultan el reloj de pared.

## 2. Checkpoint y restauración

El documento versionado de guardado (esquema 9) conserva CurrentTick y TicksPerSecond, recursos temporales, IDs y huellas de solicitudes de impactos comprometidos, outbox, un journal del tick pendiente, estado del scheduler y acciones activas, snapshots de las políticas de admisión externas, snapshots espaciales actual/anterior, ledger de impactos por arma, estado de rearme de contactos y manifiesto de assets de movimiento (ID, versión y SHA-256). También conserva los dominios de personaje, wallet y energía actualmente incorporados.

El checkpoint interno del runtime tiene versión propia (actualmente versión 2), independiente del esquema 9 del documento general de guardado. En versión 2, el snapshot del scheduler contiene únicamente ejecuciones activas; los pendientes de COMBAT-010 se guardan en `PlayerActionAdmission`, y los comandos FIFO que se encuentren en saves antiguos se guardan temporalmente en `LegacyQueuedActions`. Los dos snapshots de política se escriben en la misma captura que el scheduler. El campo heredado `Scheduler.PendingActions` no se serializa en versión 2.

Los checkpoints internos antiguos sin `SchemaVersion` se interpretan como versión 1. El host valida y extrae `Scheduler.PendingActions`, conserva IDs y orden en `LegacyQueuedActions`, restaura el scheduler con su campo pendiente vacío y vuelve a guardar en versión 2. No se descartan silenciosamente las solicitudes heredadas. Una restauración directa del scheduler que todavía reciba pendientes falla explícitamente para obligar a que el host ejecute esta migración.

SQLite almacena el documento versionado completo como payload por slot. El serializer y las migraciones JSON históricas (esquemas 1–9) se reutilizan dentro del payload; el JSON heredado puede importarse a un slot nuevo sin modificar ni eliminar el archivo original. JSON authored/static sigue siendo contenido y no se importa al almacén de partidas.

- Antes de avanzar movimiento, scheduler o reloj, el runtime persiste un journal con TickId determinista, instante, duración, fase, IDs ordenados de impactos y huellas SHA-256 de sus intenciones.
- Los ImpactId se derivan del tick y ordinal. La huella de idempotencia corresponde a la intención de la solicitud, no al resultado mutable recalculado; un reintento tras un commit parcial no vuelve a aplicar el mismo impacto.
- Cuando el lote de impactos termina, el runtime persiste en una sola transacción el snapshot scheduler/espacial y la fase `TemporalPending` junto al nuevo instante. La recuperación temporal ocurre después de ese checkpoint.
- Si la fase temporal queda incompleta, el journal bloquea el siguiente tick. `RetryTemporalPhase` procesa únicamente los combatientes que aún no confirmaron el intervalo. Si el proceso cae tras completar la fase pero antes de limpiar el journal, la recuperación vuelve a ejecutar una pasada idempotente y cierra el tick.
- Si el proceso cae durante la fase `ImpactPending`, el guardado conserva el estado anterior al tick y los IDs/huellas del lote. El host debe volver a suministrar la misma lista ordenada de solicitudes; el runtime valida tick, duración, cantidad y huellas antes de reintentar. El payload completo de cada solicitud todavía no se reconstruye autónomamente desde el journal.
- El runtime restaura acciones activas/pendientes, sus IDs y progreso, los dos snapshots espaciales, el ledger de impactos y el rearme de contactos. Si el checkpoint de scheduler/espacio quedó un tick detrás de un commit temporal, reproduce el avance desde el último snapshot duradero.
- Los assets de movimiento no se copian al save: se recargan desde contenido externo y se valida su ID, versión y hash. Una discrepancia falla de forma explícita.
- Las partidas heredadas sin checkpoint de runtime comienzan con scheduler y estado espacial inactivos/vacíos; no se inventan acciones ni posiciones.
- El checkpoint es monotónico y la frecuencia queda ligada al documento de guardado. SQLite utiliza transacciones y compare-and-swap por revisión de slot; una instancia obsoleta recibe conflicto explícito y no sobrescribe silenciosamente el estado más reciente.

## 3. Registro autoritativo de combatientes

- RegisterCombatant(CombatTemporalState) es la ruta de bajo nivel para escenarios/adaptadores que ya construyeron el estado temporal.
- RegisterCombatant(CombatantDefinition) deriva estadísticas, construye recursos y registra la entidad en el instante lógico actual.
- AttachRestoredCombatant(CombatantDefinition) adjunta una definición reconstruida a un estado temporal restaurado sin reinicializar recursos.
- SetCombatantActive conserva el estado al desactivar y permite reactivar en el instante actual.

CombatantDefinition.ForPlayer toma identidad y atributos actuales de PlayerCharacter. Para enemigos y jefes, el contenido suministra rol, atributos de cálculo, máximos de Vitalidad por barra, máximo de Postura y política de Deuda. Un jefe utiliza CombatantRole.Enemy con perfil de varias barras.

CreateImpactContext genera un contexto para una entidad activa y adjunta, reuniendo atributos, rol, contratos ofensivos/defensivos/de resonancia, recursos actuales, deuda y revisión. Las estadísticas derivadas se componen desde el perfil; el estado temporal se vuelve a leer al solicitar cada contexto.

Tras reiniciar, el host reconstruye definiciones desde el estado persistido y contenido autoritativo y adjunta cada combatiente que deba participar. El save payload no pretende ser el guardado completo del mundo.

## 4. Procesamiento de un paso lógico

Hay dos rutas relevantes:

- AdvanceAndProcess: ruta de bajo nivel para lotes cuyos contactos ya fueron validados por el llamador.
- AdvanceAndProcessScheduled: ruta programada que valida propiedad/rol, tipo de acción/categoría y ventana activa antes de resolver el impacto.

El runtime avanza scheduler y reloj lógico. La ruta programada no determina por sí sola si hubo contacto geométrico: el candidato debe proceder de la ruta de contacto correspondiente o de un llamador que ya validó el contacto.

El tick se journaliza antes de avanzar. Tras confirmar el lote de impactos, el host guarda el snapshot espacial/scheduler y marca `TemporalPending` antes de procesar recuperación y descarga. El siguiente tick queda bloqueado hasta cerrar ese journal. El orden de impactos es el orden explícito de la lista suministrada; el journal conserva y valida sus huellas.

`RetryTemporalPhase` reintenta exclusivamente la fase temporal cuando el journal ya alcanzó `TemporalPending`. Si el journal sigue en `ImpactPending`, el host debe reenviar exactamente las mismas solicitudes ordenadas para reanudar el lote.

## 5. Atomicidad de impactos y outbox

Cada solicitud tiene un ImpactId estable. El almacén valida revisiones de participantes y confirma de forma atómica por impacto los recursos, Deuda, revisiones, ImpactId, resultado y actualización de outbox.

La entrega de outbox es al menos una vez. RetryImpactOutbox reintenta notificaciones sin aplicar daño otra vez. Los consumidores externos necesitan deduplicación durable por ImpactId.

La atomicidad es por impacto, no por lote completo. Si un impacto posterior falla, los anteriores ya confirmados permanecen confirmados. El error del lote no significa que nada haya sido aplicado.

## 6. Persistencia y límites

- SQLite mantiene múltiples slots, transacciones, WAL, foreign keys, busy timeout y compare-and-swap por revisión.
- El payload del slot conserva el documento de guardado versionado; no se han dividido los dominios en tablas autoritativas independientes.
- El checkpoint cubre scheduler, acciones, snapshots espaciales y trackers de contacto del runtime de combate; no constituye todavía un guardado integral del mundo ni de todos sus dominios.
- El journal conserva IDs y huellas de solicitudes, pero no serializa todavía el payload completo necesario para reconstruir una solicitud sin que el host la vuelva a suministrar.
- Los mapas corporales y otros contenidos authored se vuelven a adjuntar desde el contenido autoritativo; no se duplican dentro del save.
- No se implementan listado, copia, eliminación de slots, cloud sync ni resolución de conflictos entre dispositivos.
- La sincronización entre instancias se limita a detección de escrituras obsoletas por revisión; no existe merge automático de estado autoritativo.
- Los sinks headless son adaptadores de observación, no un Event Bus de producción.

## 7. Geometría y combate

El runtime ahora dispone de geometría arma-cuerpo y arma-arma, mapas corporales, detección de contacto, cinemática y muestreo adaptativo de barridos. La prueba PR #74 valida un primer impacto geométrico arma-cuerpo dentro de un intercambio corto entre dos jugadores. El contraataque posterior usa la ruta de impacto programado y no debe describirse como un segundo barrido geométrico.

PR #73 integra la resolución de choque entre dos tracks activos de armas. El resolvedor no aplica impulso de actor, daño, desarme ni bind persistente.

## 8. Trabajo pendiente

- Locomoción libre, esquiva/salto espaciales completos y política de mezcla de root motion.
- Integración geométrica para todas las rutas y situaciones simultáneas.
- Binds persistentes y transiciones tácticas; desarmes e impulsos requieren contratos separados.
- Combate prolongado de principio a fin y campaña integrada más amplia.
- Persistencia espacial y guardado integral del mundo.
- Event Bus de producción y consumidores externos duraderos.

La implementación debe seguir distinguiendo capacidades especificadas, implementadas, integradas y validadas mediante escenarios concretos.
