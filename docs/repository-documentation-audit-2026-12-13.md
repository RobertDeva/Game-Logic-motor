# Auditoría documental del repositorio — 13 de diciembre de 2026

**Proyecto:** Mythical Exodus  
**Repositorio:** `RobertDeva/Game-Logic-motor`  
**Rama y referencia revisada:** `main` — `6224004fb0eb5285341986f578ebd1ea07875b7a`  
**Propósito:** registrar las discrepancias documentales detectadas y los cambios realizados para que la documentación refleje el código integrado, sin confundir especificaciones con implementaciones.

## 1. Alcance y método

Se contrastaron README, arquitectura, auditoría arquitectónica y documentos específicos de línea temporal, scheduler, entrada Block, runtime defensivo, integración temporal, presión de Postura, Resonancia y persistencia. También se contrastaron los cambios integrados por PR #38, #39, #41 y #42 con los límites descritos en sus documentos.

La revisión es dirigida; no constituye una auditoría línea por línea de todo el repositorio ni una nueva validación matemática del balance. La CI asociada al commit de referencia terminó correctamente. No se atribuye a esta revisión una ejecución local de pruebas.

## 2. Discrepancias detectadas

| Documento | Discrepancia | Corrección aplicada |
|---|---|---|
| `README.md` | Declaraba pendiente el scheduler y mantenía estados antiguos de integración | Actualizado con scheduler, validación temporal de impactos y límites espaciales |
| `docs/architecture.md` | Describía la fase inicial y no reflejaba capacidades posteriores | Reescrito como arquitectura y estado actual |
| `docs/architecture-audit.md` | Commit, matriz y secuencia de trabajo anteriores a PR #41/#42 | Reauditado con referencia `6224004` |
| `combat-action-timeline-foundation-v1.md` | Scheduler/host headless aparecían como pendientes | Actualizadas integraciones completadas y pendientes |
| `block-input-interpretation-v1.md` | Decía que la unidad no estaba integrada en main | Actualizado en PR #38 y conectado al scheduler/runtime headless en PR #45 |
| `shared-defensive-combat-runtime-v1.md` | Presentaba todo el runtime como pendiente | Distingue componentes parciales de runtime completo pendiente |
| `combat-temporal-runtime-integration.md` | Decía que scheduler y máquina temporal estaban pendientes; esquema v5 como activo | Actualizado a scheduler integrado y esquema compartido v8 |
| `posture-pressure-and-recovery.md` | Indicaba que faltaba conectar el host al scheduler | Actualizado; la entrada y la base espacial ya están conectadas; geometría y contacto siguen pendientes |
| `posture-impact-resonance-model.md` | Describía composición del host como pendiente | Actualizado con host y scheduler integrados |
| `player-character-persistence-v1.md` | Refería v6/v7 como esquema compartido activo | Corregido a v8 |
| `soul-wallet-persistence-v1.md` | Describía la escritura activa como v7 | Corregido a v8 y migraciones históricas |
| `combat-design-decisions.md` | Fecha de actualización anterior a los últimos cambios | Actualizada al 13/12/2026 |

## 3. Estado técnico que debe conservar la documentación

### Implementado e integrado

- Modelo de línea temporal de acciones en Domain.
- Scheduler determinista por encuentro, integrado con `HeadlessCombatRuntime`.
- Acciones concurrentes únicamente cuando sus perfiles lo permiten.
- Colas, cancelaciones y compromiso conforme a las ventanas/perfiles declarados.
- Pruebas con dos instancias reales de `PlayerCharacter` sobre reloj compartido.
- Interpretación de entrada `Block` y resolución de respuesta defensiva como unidad independiente (PR #38).
- Validación de impactos programados contra identidad/propiedad, rol/tipo de acción y ventana activa de hitbox (PR #42).
- CI .NET satisfactoria en el commit de referencia.

### Parcial: no afirmar integración de extremo a extremo

- La unidad `Block` todavía no consume entradas del host ni la fase real del scheduler.
- El scheduler conoce ventanas temporales de hitbox, pero no hay hitboxes físicas ni detección geométrica.
- La ruta programada recibe candidatos de impacto; no los genera a partir de contacto.
- La especificación defensiva común sigue siendo parcialmente implementada.

### Pendiente

- Conexión de entradas de ataque y Block al scheduler.
- Geometría, colisiones, detección de contacto y generación de candidatos de impacto.
- Hitboxes físicas, consultas barridas, colisiones y generación de candidatos.
- Esquiva y salto físicos sin i-frames.
- Empuje de bloqueo normal durante salto según COMBAT-006.
- Contraataques contextuales automáticos desde pasivas.
- Prueba integral del combate de principio a fin entre dos personajes.
- Event Bus de producción y guardado completo del mundo.

## 4. Límites de persistencia y consistencia

- El documento JSON compartido activo es v8.
- Incluye personajes, wallets de Almas, estado runtime de energías y estado temporal de combate.
- No equivale a guardado integral del mundo ni incluye todos los dominios de personaje.
- La coordinación de escritura/CAS se limita a una instancia del proceso.
- La atomicidad de impactos es por impacto, no por lote global.
- El checkpoint temporal avanza antes de resolver el lote.
- La outbox ofrece entrega al menos una vez y exige deduplicación durable en consumidores externos.

## 5. PR #35 anterior

El PR #35 se preparó sobre un commit anterior a las integraciones de scheduler y validación temporal de impactos. Su documentación no debe fusionarse sin rebasar/actualizar. Esta actualización se realiza desde el `main` vigente y sustituye la referencia histórica de ese borrador; no se reutilizan sus afirmaciones desactualizadas.

## 6. Regla de mantenimiento documental

En cada PR que cambie una capacidad del runtime:

1. Actualizar el documento específico del subsistema en el mismo cambio.
2. Actualizar la matriz de `architecture-audit.md` cuando cambie el estado de una capacidad.
3. Actualizar README solo si cambia el resumen público, los enlaces principales o la estructura.
4. Usar estados precisos: **especificado**, **implementado**, **integrado**, **validado** o **pendiente**.
5. No declarar una integración completa por la mera existencia de contratos, clases o pruebas unitarias.
6. Registrar por separado límites conocidos y pruebas realmente ejecutadas.

La documentación debe describir el estado comprobable de `main`, no el estado de una rama de trabajo ni un plan futuro.


## 7. Addendum — integración de entradas de combate (PR #44 y #45)

**Referencia posterior:** `main` — `9ad5409f286ed9dc01b5c99034ab812bd6b60fb8`.

Después de la auditoría documental inicial se completó la Fase 1 de enrutamiento lógico de entradas:

- `CombatActionInputRouter` conecta `CombatActionRequest` y comandos normalizados al scheduler del encuentro.
- El router procesa fotogramas de la única entrada `Block`, evita solicitudes activas/pendientes duplicadas y conserva el intent por fotograma.
- `ScheduledCombatImpactRequest` puede transportar el intent defensivo del defensor.
- `HeadlessCombatRuntime` comprueba si la acción Block del defensor está en fase `Active`, combina esa fase con el estado mantenido y la activación perfecta, y pasa la respuesta seleccionada al único `CombatImpactResolutionCoordinator`.
- La compatibilidad entre Dodge, Jump y Run y las acciones concurrentes se evalúa simétricamente, sin depender del orden de solicitud.
- Se añadieron pruebas headless para enrutamiento, concurrencia en ambos órdenes, bloqueo normal, liberación antes del impacto y activación de bloqueo perfecto.
- Las PR #44 y #45 y la ejecución de CI posterior a la integración terminaron correctamente.

La Fase 1 no añade lectura de dispositivos físicos ni bindings del cliente. Tampoco implementa movimiento, geometría, detección de contacto ni un combate integral. Los impactos programados continúan requiriendo un candidato de contacto validado por una capa espacial futura.


## 8. Addendum — fundación espacial autoritativa (PR #47)

**Referencia de trabajo:** rama `phase-2/authoritative-spatial-movement`, commit `950a2127bb82ba884aa8be39c978e7cb6a565afd`. La CI inicial de esta PR detectó una expectativa incorrecta en una prueba de velocidad; se corrigió y la nueva ejecución completó build y 472/472 pruebas. La integración en `main` queda pendiente hasta la revisión y merge de PR #47.

- Se incorporan `CombatVector3` decimal, `CombatFacing` planar normalizado y `CombatantSpatialState` inmutable.
- `CombatRootMotionProfile` almacena desplazamientos locales acumulativos por keyframes y calcula deltas por tick mediante interpolación decimal.
- `CombatActionTimelineDefinition` admite un perfil root motion opcional cuya duración no puede superar la fase de movimiento de la acción.
- `CombatSpatialSimulation` transforma el desplazamiento local según la orientación y actualiza posición/velocidad en cada tick lógico.
- `HeadlessCombatRuntime` avanza la simulación espacial en el mismo reloj que el scheduler, aplicando el último delta antes de retirar una acción completada.
- El scheduler encola una segunda acción con root motion si su ejecución simultánea exigiría una política de mezcla aún no definida.
- Las pruebas cubren transformación por orientación, movimiento por ticks, muestras inválidas, secuencia temporal, protección de mezcla y conexión runtime.

Límites: no hay locomoción libre, geometría, colisiones, detección de contacto, persistencia espacial, movimiento físico de esquiva/salto ni implementación de COMBAT-006. El registro inicial coloca al combatiente en el origen con orientación +Z; un adaptador puede suministrar otro estado autoritativo.
