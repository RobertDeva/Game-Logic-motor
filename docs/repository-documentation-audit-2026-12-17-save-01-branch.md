# Auditoría documental — SAVE-01 y persistencia modular (17 de diciembre de 2026)

**Rama:** `feature/headless-combat-encounter-restart-v1`  
**PR:** #96 — abierta, en borrador y sin fusionar.  
**Alcance:** reconciliación de documentación de entrada, arquitectura, persistencia, progresión y validación con el código de la rama. Esta auditoría complementa, no sustituye, la auditoría histórica del baseline `main` del 13 de diciembre.

## 1. Resultado

Se detectaron contradicciones heredadas de etapas anteriores del diseño SAVE-01. En particular, varias páginas seguían afirmando que SQLite era el backend principal, que `JsonFileSaveTransactionStore` no estaba conectado al host, que el runtime modular solo tenía tres secciones player-owned o que el host headless continuaba usando exclusivamente el agregado legacy. Esas afirmaciones ya no describían la rama PR #96.

La documentación de esta rama se ha reconciliado con la implementación modular: archivos JSON `.sav` por slot, cuatro secciones player-owned, estado temporal de encuentro en memoria, autorización fail-closed, importador explícito JSON/SQLite y compatibilidad legacy sin dual-write.

## 2. Documentos actualizados

| Documento | Reconciliación realizada |
|---|---|
| `README.md` | Fecha/estado de rama; diferencia entre runtime modular `.sav` y constructores legacy JSON/SQLite; estado no fusionado de PR #96. |
| `docs/architecture.md` | Separación entre baseline histórico `main` y capacidades SAVE-01 de la rama; backend modular y límites de persistencia. |
| `docs/architecture-audit.md` | Suplemento de auditoría de SAVE-01 sin reescribir el dictamen histórico de `main`. |
| `docs/complete-mechanics-validation-matrix.md` | Matriz y escenarios de persistencia actualizados para `.sav`, CAS, recuperación e importación explícita. |
| `docs/independent-save-system-contract-v1.md` | Secciones, loader, composición modular, autoridad y límites de migración corregidos. |
| `docs/atomic-character-combat-transactions-v1.md` | Participantes reales de la transacción y restricción a un límite seguro de descanso documentados. |
| `docs/player-character-persistence-v1.md` | Backend modular y rutas legacy diferenciados. |
| `docs/soul-wallet-persistence-v1.md` | Wallet descrita como parte del snapshot `.sav` de cuatro dominios. |
| `docs/sqlite-game-save-storage-v1.md` | Reetiquetado como ruta heredada de compatibilidad, no como backend modular SAVE-01. |
| `docs/safe-combat-save-policy-v1.md` | Reescrito según la composición modular, las cuatro secciones, interrupción, autorización, progresión y límites. |
| `docs/save-01-modular-runtime-migration-v1.md` | Fases A/B marcadas como implementadas en la rama; cutover separado de la integración técnica. |
| `docs/phase-1-lifecycle-memory-campaign.md` | Estado histórico corregido: PR #81 está fusionada y su CI/benchmarks quedaron validados. |
| `docs/phase-2-atomic-impact-transaction.md` | Estado corregido: PR #13 está fusionada y su workflow de validación pasó. |
| `docs/combat-temporal-runtime-integration.md` | Alcance delimitado a los constructores legacy JSON/SQLite; referencia a la ruta modular actual. |
| `docs/runtime-checkpoint-and-action-event-delivery-v1.md` | Separación entre limitación de checkpoints legacy y exclusión de checkpoints en el runtime modular. |
| `docs/player-energy-runtime-state-v1.md` | Diferencia entre schema JSON v8 legacy y sección modular `player.energies` schema v1. |
| `docs/player-combat-resource-integration-v1.md` | Aclaración de que la persistencia temporal descrita corresponde a la ruta legacy. |
| `docs/player-combat-survival-save-contract-v1.md` | Estado de importación/cutover actualizado; eliminada la afirmación de que el runtime de esta rama sigue usando solo el agregado legacy. |
| `src/MythicalExodus.Application/Persistence/IGameSaveTransactionStore.cs` | Comentario del contrato actualizado para reflejar supervivencia y energía como participantes de la transacción. |

Los documentos `docs/save-01-host-lifecycle-contract-v1.md`, `docs/save-01-modular-runtime-migration-v1.md` y `docs/world-enemy-reset-after-interrupted-session-v1.md` se revisaron como referencias de estado y se conservaron con sus límites explícitos: host world-safety aún depende de hechos reales del mundo, el rollback espacial es futuro y el cutover real requiere validación por instalación.

## 3. Contrato vigente que la documentación debe preservar

1. El snapshot modular `.sav` incluye exactamente `player.characters`, `player.souls`, `player.energies` y `player.combat-survival`.
2. El estado temporal restante del encuentro vive en memoria y no se reanuda después de una interrupción.
3. Enemigos, ledger/outbox, reloj, scheduler, acciones, intenciones, geometría y checkpoints operativos no pertenecen al snapshot player-owned.
4. `SaveAtRest` y `CompleteCombat` requieren autorización explícita. El host aporta hechos autoritativos; la UI o la ausencia de acciones no bastan.
5. `TryCommitPlayerProgression` se rechaza durante combate y requiere autorización de descanso. Un fallo de autorización, snapshot temporal obsoleto o conflicto CAS no debe modificar el estado temporal ni el snapshot durable.
6. La ruta legacy JSON/SQLite permanece disponible por compatibilidad. La importación hacia `.sav` es explícita, unidireccional, con lease exclusivo, sin sobrescribir destino y sin alterar el origen.
7. La cobertura de schemas legacy v1-v9 utiliza fixtures generados; no equivale a validar archivos reales archivados de todas las versiones.
8. No existe todavía persistencia completa del mundo ni restauración espacial real de enemigos participantes.

## 4. Pendientes documentales y técnicos

- Mantener separada la descripción del baseline `main` de la descripción de la rama PR #96 hasta que haya un merge autorizado.
- Cuando se obtengan archivos legacy reales, añadir resultados de importación y validación por versión sin sustituirlos por fixtures sintéticos.
- Cuando exista el adaptador persistente del mundo, actualizar el contrato de seguridad con sus fuentes autoritativas y pruebas reales; no anticipar esa implementación.
- Revisar nuevamente la documentación de integración tras el cierre de PR #96 y después de cada cambio de arquitectura de persistencia.

## 5. Criterio de mantenimiento

Las especificaciones funcionales pueden describir capacidades futuras, pero deben etiquetarlas como diseñadas o pendientes. Las auditorías deben indicar rama, commit y fecha. Una capacidad solo puede figurar como implementada cuando existe código y evidencia de prueba en la misma línea de trabajo; una prueba con proveedor controlado no demuestra la existencia del sistema de mundo real.
## 6. Hallazgo de concurrencia adicional

La auditoría de `TryCommitPlayerProgression` encontró que la entidad `PlayerCharacter` define igualdad por identidad. La comprobación de snapshot esperado se cambió para comparar por valor identidad, clase, baseline inicial, atributos actuales y ciclo de vida. Se añadieron pruebas de regresión para el mismo ID con atributos obsoletos, snapshot temporal obsoleto, denegación de seguridad y conflicto CAS entre dos sesiones modulares. El objetivo es impedir que una sesión obsoleta debite Almas o publique una progresión basada en un personaje desactualizado.

## 7. Validación CI de la corrección transaccional

El commit de código/pruebas `3d1bf9284c10bea542fd3831d69bbccefab2e803` completó correctamente los workflows push (#50158919170) y pull_request (#50158930148). En ambos terminaron con éxito Restore, Build, Test, BenchmarkDotNet y Upload performance reports. Los commits posteriores de esta rama hasta este informe son actualizaciones documentales; no modifican el código ni las pruebas.
## 8. Serialización de repositorios y validación de progresión

La revisión posterior detectó que los métodos de repositorio delegaban directamente en `JsonPlayerSaveStateStore` sin adquirir el gate de `ModularPlayerCombatRuntimeStore`. Esto permitía que una escritura de wallet/personaje/energía se intercalara con la captura de supervivencia y el commit de descanso. La fachada ahora serializa todas las operaciones player-owned —lecturas, escrituras, actualizaciones y borrados— con el mismo gate usado por lifecycle, combate temporal y progresión.

La transacción durable también refuerza las invariantes de `PurchaseAttributePoint`: conserva clase, baseline inicial y ciclo de vida; acepta exactamente un punto en un único atributo; y exige que la wallet se debite y avance su revisión exactamente una vez. Se añadieron pruebas de concurrencia y de rechazo de cambios de clase/créditos indebidos. Esta validación es complementaria a la capa de aplicación, que comprueba el coste aprobado, la propiedad, el perfil de combate y los seis máximos de energía derivados.

También se cerró la integridad referencial al eliminar personajes: la ruta modular elimina en conjunto wallet, energía y supervivencia; la fachada rechaza la operación si el personaje sigue registrado en el estado temporal del combate. Las pruebas verifican el snapshot posterior sin registros huérfanos y la protección de personajes aún registrados.

La CI previa validó el commit `3d1bf9284c10bea542fd3831d69bbccefab2e803`, antes de la nueva cobertura de invariantes de energía. Para el HEAD `63519f94d8ea7f3909b34219d80d5931a93b9e35`, la consulta de workflows push/pull_request y del estado combinado no devuelve ejecuciones ni checks. Por tanto, la nueva prueba todavía no puede declararse validada por CI; queda pendiente una ejecución confirmada.
## 9. Integridad de energía durante la progresión

La revisión de la frontera transaccional detectó que el contrato modular validaba identidad y revisión del estado de energía, pero no impedía que un snapshot actualizado suministrado por el llamador cambiara las cantidades actuales o los indicadores de desbloqueo durante una compra de atributo. La capa de aplicación documentaba que esos valores debían conservarse, pero esa regla no estaba protegida en la frontera durable.

`JsonPlayerSaveStateStore.TryCommitPlayerProgression` ahora exige que las seis cantidades actuales, los identificadores de pool y los tres indicadores de desbloqueo permanezcan iguales entre los snapshots esperado y actualizado. Los máximos pueden cambiar para reflejar los atributos nuevos; el caso de uso de aplicación sigue verificando que esos máximos coincidan con las estadísticas derivadas. Se añadieron pruebas que intentan introducir una restauración de energía y un desbloqueo de especialización dentro de una progresión, y comprueban que ambos intentos se rechazan sin alterar personaje, wallet, energía, combate ni snapshot durable.

Este control cierra una discrepancia entre el comportamiento descrito y el contrato real. No sustituye las pruebas de progresión completa desde el host ni cambia la política independiente de restauración de energía mediante consumibles o descanso.
## 10. Validación de la corrección de energía

Los workflows push y pull_request de los commits de implementación `0bedc6562aeb771812a24470b2d94457e84bc261` y pruebas `ce4a47bb6a922d85d4b86eca44758b803176f8e2` completaron Restore, Build y Test correctamente. En la consulta posterior, BenchmarkDotNet seguía en ejecución y la carga de informes estaba pendiente. El HEAD de la rama incluye después actualizaciones documentales; sus workflows también estaban en curso al registrar este informe. No se declara la CI completa hasta que benchmarks y publicación de informes finalicen.


## 11. Proyección derivada y publicación transaccional de caché

La auditoría del recorrido PurchaseAttributePoint encontró que Compose(updatedDefinition) llamaba a DerivedStatisticsProjectionCache.GetOrUpdate antes del commit durable. Aunque el contrato transaccional protegía los datos persistidos, un rechazo por seguridad o CAS podía dejar la caché rebuildable adelantada respecto al personaje confirmado. Los consumidores actuales usan la composición adjunta, pero esa mutación anticipada debilitaba la invariante de que un intento fallido no publica estado derivado.

Se añadió DerivedStatisticsProjectionCache.Preview, que calcula un snapshot candidato sin modificar la entrada registrada. La compra usa esa proyección para validar recursos y máximos de energía; solo después de que TryCommitPlayerProgression confirma el snapshot durable publica los atributos en la caché mediante GetOrUpdate y sustituye la composición adjunta. Se añadió una prueba de regresión que verifica que Preview no cambia revisión ni valores de la proyección existente.

Esta corrección mantiene el cálculo de estadísticas separado de la publicación de su proyección: una operación rechazada no avanza la caché. La prueba unitaria se añadió en DerivedStatisticsProjectionCacheTests; La validación CI quedó completada en los workflows push #50244234499 y pull_request #50244242118, con Restore, Build, Test, benchmarks y publicación de informes exitosos.


## 12. Coherencia de perfiles durante UpdateDefinition

La revisión de los contratos de Vitalidad/Postura encontró que UpdateDefinition también componía el perfil candidato mediante GetOrUpdate antes de validar la transición explícita de recursos y antes de confirmar la revisión temporal. Aunque el estado de combate rechazado no se aplicaba, la caché derivada podía adelantarse al perfil realmente adjunto.

UpdateDefinition ahora calcula el candidato con DerivedStatisticsProjectionCache.Preview, valida identificadores y máximos de Vitalidad/Postura y ejecuta TryCommit. Solo después de una confirmación temporal exitosa publica la nueva proyección con GetOrUpdate y sustituye la definición adjunta. Por tanto, tanto PurchaseAttributePoint como UpdateDefinition siguen la misma regla de no publicar proyecciones candidatas antes del commit correspondiente.

Se añadió `Updating_definition_after_temporal_cas_conflict_does_not_publish_candidate_statistics` en `CombatantRegistrationServiceTests`. Un decorador de `ICombatTemporalStateStore` simula una mutación concurrente justo antes de `TryCommit`, provoca el rechazo CAS y comprueba directamente que la revisión y el valor de Vitalidad de la proyección inyectada permanecen en el perfil confirmado anteriormente. La prueba complementa la cobertura existente de conservación de valores actuales, rechazo de transiciones implícitas y no mutación de `Preview`. La cobertura quedó validada en los workflows push #50244234499 y pull_request #50244242118; ambos completaron Restore, Build, Test, benchmarks y publicación de informes con éxito.


## 13. Exclusividad de identidad entre jugador y combatientes hostiles

La auditoría del filtro de supervivencia encontró que `ModularPlayerCombatRuntimeStore.CapturePlayerSurvival` reconoce los estados player-owned por coincidencia de EntityId con un personaje guardado. Esa proyección es correcta bajo la invariante de que una identidad de personaje no puede reutilizarse con otro rol, pero la API headless no protegía explícitamente el caso de registrar un Enemy/Boss con el mismo EntityId de un PlayerCharacter guardado que todavía no estuviera registrado en el encuentro.

En ese caso límite, el estado temporal hostil podía ser proyectado como Vitalidad/Postura del jugador durante el siguiente guardado. Se añadió una validación en las rutas headless de registro por definición, registro de estado con rol y reanexión: un ID ya poseído por un personaje guardado no puede registrarse con rol Enemy/Boss. La prueba `Saved_player_identity_cannot_be_reused_by_an_enemy_combatant` comprueba que el registro se rechaza antes de insertar estado temporal.

La validación se aplica en la frontera host, donde están disponibles tanto el rol como el repositorio de personajes; no altera el modelo temporal compartido ni añade metadatos de rol a la sección player-owned. La corrección quedó validada en los workflows push #50244234499 y pull_request #50244242118: ambos completaron Restore, Build, Test, benchmarks y publicación de informes con éxito.


## 14. Registro temporal de bajo nivel y propiedad de identidad

La corrección de exclusividad jugador/enemigo de la sección 13 cubría las APIs que reciben `CombatantRole`, pero la auditoría de las sobrecargas reveló otra entrada: `RegisterCombatant(CombatTemporalState)` no recibe rol. Al aceptar un ID ya perteneciente a un `PlayerCharacter` guardado, permitía insertar estado temporal bajo una identidad player-owned sin demostrar si era Player, Enemy o Boss. Eso dejaba abierta la misma ambigüedad que el filtro `CapturePlayerSurvival` debe evitar.

La API sin rol ahora rechaza cualquier identidad que ya tenga un personaje guardado y exige usar la sobrecarga explícita. La sobrecarga con rol valida la compatibilidad de identidad y delega en un núcleo privado común, evitando que la ruta Player válida vuelva a pasar por la restricción de la API sin rol. Las pruebas que registraban jugadores guardados mediante el método sin rol se actualizaron para declarar `CombatantRole.Player`; los usos sin rol para estados temporales sin personaje persistido conservan su comportamiento.

Se añadió `Saved_player_identity_requires_explicit_role_for_low_level_temporal_registration`, que verifica rechazo sin inserción por la API sin rol y aceptación por la ruta explícita Player. La corrección de la sección 14 quedó validada en los workflows push #50246934501 y pull_request #50246943406: ambos completaron Restore, Build, Test, benchmarks y publicación de informes con éxito. La sección 15 quedó validada en los workflows push #50247261006 y pull_request #50247270511: ambos completaron Restore, Build, Test, benchmarks y publicación de informes con éxito.


## 15. Identidad del recurso Postura al restaurar supervivencia

La revisión de la validación del perfil persistido encontró que `Register` y `AttachRestored` comparaban el máximo de Postura, pero no el identificador del pool. A diferencia de `UpdateDefinition`, esas rutas podían aceptar un `ResourcePool` con identidad distinta y máximo coincidente, dejando una referencia de recurso que no correspondía al perfil derivado autoritativo.

Se unificó la validación mediante `MatchesPostureProfile`, que exige igualdad de identificador y máximo en registro, reanexión y actualización. Además, `Register` y `AttachRestored` ahora calculan el perfil candidato mediante `DerivedStatisticsProjectionCache.Preview` y publican la proyección compartida solo después de que la operación de registro/reanexión ha superado sus validaciones y se ha aplicado al estado temporal. Esto evita dejar una entrada de caché para una definición rechazada por un perfil de supervivencia incompatible o por ausencia de estado restaurado.

Se añadieron pruebas para que `Register` rechace supervivencia guardada con ID de Postura ajeno y para que `AttachRestored` rechace estado temporal con ese mismo desajuste; ambas verifican que no se publique una proyección derivada en el fallo. La sección 15 quedó validada en push #50247261006 y pull_request #50247270511; ambos completaron Restore, Build, Test, benchmarks y publicación de informes con éxito.


## 16. Protección simétrica contra reclamación tardía de identidad

La validación de las secciones 13 y 14 impedía registrar un Enemy/Boss (o un estado temporal sin rol) cuando ya existía un `PlayerCharacter` con el mismo ID. La auditoría de orden inverso encontró que todavía era posible registrar primero un Enemy y guardar después un `PlayerCharacter` con ese ID mediante la propiedad pública `PlayerCharacters`. Como `CapturePlayerSurvival` identifica los registros player-owned por personaje persistido, esa secuencia podía volver a clasificar el estado hostil como supervivencia del jugador.

`HeadlessCombatRuntime.PlayerCharacters` ahora expone una fachada que valida la operación `Save`: si el ID ya está registrado en el estado temporal, solo permite guardar el personaje cuando `CombatantRegistrationService` confirma que existe una definición adjunta con rol Player. Así, los dos órdenes de operación quedan protegidos: primero guardar jugador y luego registrar combatiente, o primero registrar combatiente y luego guardar jugador. La comprobación y escritura comparten `_identityGate` con las rutas headless de registro/reanexión, para que dos llamadas concurrentes no puedan intercalar el chequeo y la mutación. Las lecturas y el borrado siguen delegándose al repositorio subyacente; la política de borrado existente sigue rechazando personajes aún registrados.

Se añadió `Player_character_cannot_claim_an_existing_enemy_or_roleless_combatant_identity`, que cubre tanto el registro previo de Enemy como el registro temporal sin rol y comprueba que el personaje no se persiste en ninguno de los casos. La ampliación simétrica quedó validada en pull_request #50247623426, incluidos Restore, Build, Test, benchmarks e informes. El workflow push #50247617030 pasó Restore, Build y Test y seguía ejecutando benchmarks; el commit de código posterior `c70f7fb1848dadaf6af8bfe84c7f4fb400610e0d`, que incluye esta protección, también pasó Build y Test en push #50247969776 y pull_request #50247977627, con benchmarks aún en ejecución.


## 17. Protección de la progresión frente al repositorio directo de personajes

La revisión del nuevo límite `PlayerCharacters.Save` encontró que, aunque ya impedía reclamar una identidad Enemy, todavía permitía sobrescribir directamente los atributos de un jugador cuya definición de combate seguía adjunta. Esa ruta podía desincronizar el `PlayerCharacter` durable respecto al perfil de Vitalidad/Postura activo y eludir `PurchaseAttributePoint`, que es la operación que coordina personaje, Almas, energías y estado temporal mediante la transacción atómica.

`CombatantRegistrationService.IsPlayerDefinitionCompatible` ahora confirma que los atributos del personaje coinciden con la definición Player adjunta. La fachada `PlayerCharacters.Save` exige esa compatibilidad cuando existe estado temporal y, si ya había un personaje persistido, rechaza cualquier cambio de clase, baseline, atributos o ciclo de vida mientras la definición esté adjunta. Las subidas de atributos deben pasar por la transacción atómica de progresión. Se conserva la escritura inicial del personaje antes del registro y la escritura inicial posterior a un registro Player cuando el perfil coincide.

Se añadió `Player_character_repository_cannot_bypass_atomic_progression_while_combat_definition_is_attached`, que intenta cambiar un atributo y guardarlo por el repositorio directo; la prueba comprueba el rechazo y que el snapshot del personaje persiste sin cambios. La primera ejecución de esta prueba detectó que el mensaje de rechazo no distinguía el conflicto de identidad del cambio de atributos. Se ajustó la fachada para emitir un error específico de progresión atómica. En el commit `c70f7fb1848dadaf6af8bfe84c7f4fb400610e0d`, los workflows push #50247969776 y pull_request #50247977627 completaron Restore, Build y Test con éxito; benchmarks e informes seguían en ejecución al registrar esta actualización.


## 18. Eliminación de personaje durante un registro temporal activo

La fachada de `PlayerCharacters` ya protegía `Save`, pero su operación `Delete` delegaba directamente en el repositorio subyacente. En las rutas modulares el store interno ya rechaza borrar un personaje que sigue registrado en el estado temporal; en las rutas legacy esa protección no estaba garantizada por la misma fachada. Eliminar el personaje mientras el combatiente seguía registrado podía hacer que la captura de supervivencia dejara de reconocer su estado como player-owned.

La fachada headless ahora serializa `Delete` con `_identityGate` y devuelve `false` si todavía existe estado temporal para ese ID. Solo delega el borrado cuando la identidad ya no forma parte del roster temporal. Esto aplica la misma regla en los runtimes legacy y modular, sin cambiar la política de cascada del store modular.

Se añadió `Player_character_repository_cannot_delete_a_character_while_its_combat_state_is_registered`, que verifica que el borrado devuelve `false` y que el personaje continúa persistido. La prueba de eliminación quedó completamente validada en push #50248059518 y pull_request #50248065877: ambos workflows completaron Restore, Build, Test, benchmarks y publicación de informes con éxito.


## 19. Fronteras públicas de escritura de Almas y energías

La revisión de los repositorios expuestos por `HeadlessCombatRuntime` encontró que, a diferencia de `PlayerCharacters`, las propiedades `SoulWallets` y `PlayerEnergies` siguen exponiendo directamente repositorios mutables. En la composición modular, `ModularPlayerCombatRuntimeStore` serializa esas llamadas con su gate, pero serializar no equivale a autorizar ni validar la transición de dominio.

### Cartera de Almas

- `SoulWallets.SaveWallet` permite reemplazar el balance y la revisión por cualquier instancia `SoulWallet`; no exige que sea una transición desde el snapshot esperado, ni valida un débito/crédito concreto.
- `DeleteWallet` permite retirar la cartera independientemente del ciclo de vida del personaje.
- En el backend legacy, `JsonCombatTemporalStateStore.SaveWallet` persiste directamente esa sustitución. En el modular, la mutación queda en sesión hasta el siguiente snapshot autorizado, pero el contenido arbitrario puede entrar en ese snapshot.
- Esto permite eludir el flujo de progresión atómica para modificar el saldo. El repositorio no contiene todavía una frontera de recompensas que autentique los créditos provenientes de combate, exploración, servicios, comercio o logros; por tanto, no se debe sustituir esta API por una prohibición general de créditos sin diseñar primero esa autoridad.

### Energías

- `HeadlessCombatRuntime.PlayerEnergies` expone `IPlayerEnergyStateRepository` mutable, por lo que el consumidor puede llamar directamente a `TryUpdateEnergyState` sin pasar por `PlayerEnergyStateService`.
- El CAS del repositorio comprueba identidad, revisión, IDs y máximos de los pools, pero no comprueba la autorización narrativa para desbloquear una especialización. Un consumidor puede construir una transición desbloqueada con el dominio y enviarla directamente al repositorio, eludiendo `UnlockAfterSpecialization`.
- `PlayerEnergyStateService.RestoreAtRest` y `UnlockAfterSpecialization` reciben booleanos (`isAtAuthorizedRestPoint` y `specializationMissionCompleted`) suministrados por el llamador. El servicio valida el booleano, pero no consulta una autoridad de mundo/host. La garantía real depende de que el host no permita que un consumidor no confiable invente esos valores.
- `SaveEnergyState` permite crear el primer estado sin validar por sí solo que sus máximos procedan de los atributos actuales del personaje; `DeleteEnergyState` permite eliminar el registro de forma independiente. En el modular, las secciones huérfanas se rechazan al guardar snapshot, pero la ausencia de estado de energía sigue siendo válida y puede alterar qué datos exige la transacción de progresión.

### Conclusión y decisión de arquitectura

Estos son hallazgos reales de frontera de aplicación, no fallos de serialización ni de CAS. No se aplicó una restricción improvisada porque el diseño necesita distinguir tres operaciones diferentes: inicialización de energía al crear personaje, transiciones ordinarias (gasto/consumibles/descanso/desbloqueos) y cambios de máximos por progresión; además necesita un canal autorizado de recompensas para las Almas. La corrección adecuada es exponer lectores en vez de repositorios mutables, mantener los escritores privados dentro del runtime y ofrecer comandos de aplicación que reciban hechos de host verificables o resultados de sistemas de recompensa autorizados. Hasta entonces, las propiedades mutables son una superficie de confianza del host y no deben exponerse a scripts, mods ni consumidores no confiables.

No se declara SAVE-01 cerrado respecto a estas dos fronteras. La siguiente fase debe diseñar y probar esos comandos antes de retirar la compatibilidad de las APIs actuales.


## 20. Revisión de cierre parcial de la frontera energética (18 de diciembre)

Esta sección actualiza y sustituye los hallazgos energéticos de la sección 19 que ya fueron corregidos en código antes del HEAD `689ad420d790b1a2fd82a2c30dfe86e5bfdda8e6`. La auditoría anterior registraba correctamente el riesgo que existía entonces, pero sus afirmaciones sobre la API pública y la autoridad ya no describen el estado actual.

### Correcciones presentes en el HEAD

- `HeadlessCombatRuntime.PlayerEnergies` expone `IPlayerEnergyStateReader`, no `IPlayerEnergyStateRepository`. La fachada privada solo delega las lecturas y no puede convertirse mediante cast al repositorio mutable.
- El repositorio mutable de energía se conserva como dependencia privada del runtime. El acceso de prueba es `internal`; no forma parte de la API pública.
- El runtime ofrece comandos explícitos: `SpendPlayerEnergy`, `RestorePlayerEnergyAtRest` y `UnlockPlayerSpecialization`. El gasto usa el servicio de aplicación y CAS por revisión.
- `RestoreAtRest` y `UnlockAfterSpecialization` ya no reciben booleanos de autorización suministrados por el llamador. Consultan `IPlayerEnergyMutationAuthority`; si no se inyecta una autoridad, el servicio rechaza la operación (fail-closed).
- La autoridad recibe el ID del jugador y, para el desbloqueo, el tipo de energía. Su implementación host debe consultar hechos autoritativos del mundo/misiones; un adaptador que simplemente confíe en datos del cliente no satisface el contrato.
- La transacción de progresión protege las seis cantidades actuales, los IDs de pool y los indicadores de desbloqueo. Solo los máximos pueden cambiar como consecuencia de las estadísticas derivadas; la capa de aplicación valida esos máximos antes del commit.
- La prueba `Public_player_wallet_and_energy_facades_cannot_be_cast_to_mutable_repositories` comprueba que las fachadas públicas no exponen las interfaces mutables. `Energy_rest_and_specialization_commands_fail_closed_without_host_authority` comprueba el rechazo por defecto y la ausencia de mutación.

### Límites que siguen abiertos

1. **Adaptador autoritativo real:** el repositorio define `IPlayerEnergyMutationAuthority`, pero todavía no contiene la integración con el sistema real de puntos de descanso ni con las misiones de especialización. Las pruebas usan autoridades controladas; no prueban que esos sistemas de mundo ya existan.
2. **Cantidad inicial al desbloquear:** `UnlockPlayerSpecialization` recibe `initialCurrent` desde el host y la autoridad actual solo permite/deniega la misión. El host debe derivar ese valor de una regla de juego confiable, nunca de una petición no confiable. Si el runtime llegara a recibir comandos de clientes/mods, el contrato deberá evolucionar para que la autoridad emita también el valor inicial canónico.
3. **Bootstrap y eliminación de energía:** `SaveEnergyState` y `DeleteEnergyState` permanecen en el repositorio de infraestructura, no en la fachada pública del runtime. Todavía no existe un comando de aplicación público que inicialice el estado desde las estadísticas derivadas al crear personaje. La eliminación modular en cascada del personaje retira el registro asociado, pero el ciclo de vida completo de creación/eliminación debe seguir cubierto por su caso de uso de personaje.
4. **Consumibles:** `RestoreFromConsumable` es interno. No se expone un comando público porque el repositorio aún no tiene un agregado/transacción de inventario que coordine consumo del objeto y restauración de energía de forma atómica. Exponerlo ahora permitiría restaurar energía sin demostrar que el consumible fue consumido.
5. **Reconfiguración:** los cambios de máximos siguen perteneciendo a la transacción de progresión. No se debe usar un comando ordinario de energía para reconfigurar pools.

### Resultado de esta fase

La superficie pública de energía del runtime ya no expone escrituras arbitrarias y los dos cambios dependientes de hechos de mundo fallan de forma cerrada sin autoridad. Por tanto, los hallazgos de exposición directa del repositorio y autorización mediante booleanos de la sección 19 quedan corregidos. SAVE-01 no queda cerrado en materia energética: permanecen los cinco límites anteriores, especialmente la integración del host real, el bootstrap del estado y la transacción de inventario.

La misma revisión confirma que los workflows asociados al HEAD `689ad420d790b1a2fd82a2c30dfe86e5bfdda8e6` finalizaron correctamente: push #50257278958 y pull_request #50257285981 completaron Restore, Build, Test, benchmarks y publicación de informes. Esta evidencia valida el código de ese HEAD; los cambios documentales de esta sección se registrarán en un commit posterior y requerirán su propia CI.


## 21. Bootstrap atómico del personaje y sus recursos iniciales (18 de diciembre)

Se cerró la ausencia de un caso de uso que coordinara la creación del personaje con sus dominios iniciales.

### Implementación

- Se añadió IPlayerCharacterCreationTransactionStore como frontera específica para crear el agregado inicial.
- PlayerCharacterCreationService crea el personaje a partir de PlayerClassDefaults, calcula las estadísticas derivadas mediante DerivedStatisticsCalculator y DerivedStatisticsContractFactory, y construye PlayerEnergyState desde el contrato de recursos.
- La creación recibe initialSoulBalance como argumento obligatorio. No se introduce una cantidad inicial de Almas por defecto ni se fija una regla de diseño no aprobada.
- JsonPlayerSaveStateStore.TryCreatePlayerAggregate valida identidad compartida y revisiones iniciales, rechaza registros preexistentes y combate activo, y confirma personaje, wallet y energía en un único snapshot modular .sav. Ante conflicto CAS o error, revierte los tres registros en memoria.
- ModularPlayerCombatRuntimeStore serializa la creación con el mismo gate de las operaciones de runtime y rechaza IDs ya registrados como combatientes.
- HeadlessCombatRuntime.CreatePlayerCharacter expone el caso de uso únicamente cuando el backend admite la transacción modular. Los backends legacy rechazan la operación de forma cerrada. La creación también rechaza una identidad ya presente en el estado temporal del runtime.

### Estado inicial aplicado por el modelo existente

- Aura, Maná y Prana se inicializan llenos hasta sus máximos derivados.
- Energía natural, poder astral y energía abisal se inicializan bloqueados y con cantidad actual cero; sus máximos se calculan desde el contrato derivado.
- El wallet se crea con el saldo explícito suministrado por el host.
- El personaje parte de la línea base aprobada para su clase y nivel 1.

La inicialización energética no introduce regeneración pasiva ni altera las reglas de progresión. El commit inicial es una transacción de creación nueva, no una restauración en descanso ni una finalización de combate.

### Cobertura añadida

- Creación y persistencia conjunta de personaje, wallet y los seis pools energéticos.
- Rehidratación tras reiniciar el runtime modular.
- Rechazo de identidad duplicada sin cambiar el agregado ni avanzar la revisión durable.
- Rechazo de creación atómica en runtime legacy.

La transacción de bootstrap ya está implementada. Siguen pendientes la integración de la autoridad de descanso/especialización con el mundo real, la fuente host confiable del valor inicial de un pool desbloqueado y la coordinación de consumibles con inventario. Las partidas antiguas sin sección/registro de energía aún requieren una política explícita de bootstrap o migración antes de depender de esos pools.


## 22. Cierre del alcance implementado de SAVE-01 (18 de diciembre)

Esta sección establece el criterio de cierre de la implementación contenida en esta rama. Sustituye cualquier frase anterior que interpretara las integraciones futuras del host o de sistemas todavía inexistentes como bloqueos para cerrar el trabajo ya implementado.

### Alcance implementado y cubierto por pruebas

- Snapshot modular player-owned .sav con secciones versionadas de personajes, Almas, energías y supervivencia de combate; exportación y restauración tipadas, validación cruzada y commit completo atómico con revisión/CAS.
- Separación entre persistencia durable del jugador y estado temporal de encuentro en memoria. La interrupción no reanuda el encuentro ni promueve mutaciones temporales no confirmadas al snapshot durable.
- Límites de guardado seguro para descanso y finalización de combate, con autoridad fail-closed y contratos para que el host proporcione hechos de seguridad.
- Protección de identidad jugador/enemigo, validación de perfiles Vitalidad/Postura, serialización de operaciones y prevención de escrituras de personaje que eludan la progresión atómica.
- Progresión atómica de personaje, débito de Almas, máximos derivados de energía y supervivencia, con protección ante snapshots obsoletos y conflictos CAS.
- Fachadas públicas de solo lectura para wallets y energía; gasto y operaciones de energía autorizadas mediante los servicios y contratos implementados.
- Créditos de Almas con recibos idempotentes y evento canónico, persistidos junto a la wallet en el snapshot modular.
- Creación atómica de personaje, wallet y seis pools energéticos iniciales; el saldo inicial de Almas se exige como argumento del host.
- Importación explícita y unidireccional de JSON/SQLite legacy, con lease de fuente, validación de esquemas y perfiles, preservación de la fuente y commit único al destino modular.
- Pruebas unitarias e integradas de las rutas anteriores y documentación de sus contratos y límites.

### Fuera del alcance de este cierre

Los puntos siguientes no se consideran defectos de la implementación de SAVE-01 ni se intentan resolver mediante abstracciones provisionales. Se integrarán con el sistema de guardado cuando sus sistemas propietarios sean implementados:

1. Adaptadores reales del mundo para descanso seguro, resolución de encuentros, mutaciones pendientes y misiones de especialización.
2. Autoridad de recompensas conectada a los eventos reales de combate, exploración, servicios, comercio y logros.
3. Coordinación atómica de consumibles con el futuro agregado/transacción de inventario.
4. Persistencia del mundo y restauración espacial de enemigos tras interrumpir encuentros.
5. Política de bootstrap/migración de personajes legacy que carezcan de estado energético, cuando se definan sus reglas de compatibilidad.
6. Ensayo de cutover con archivos legacy reales representativos y aceptación por instalación. Los fixtures de esquema existentes prueban formas históricas, no sustituyen esos datos reales.

Estos elementos quedan como integraciones futuras de sus respectivos sistemas. No se inventan ahora valores, fuentes de autoridad, contratos de inventario ni comportamientos de mundo para simular que ya existen.

### Verificación del HEAD de cierre

El HEAD 14df971433c26ccfb4a86457de528f215060fd53 completó con éxito ambos workflows: push #50333819465 y pull_request #50333830996. En los dos finalizaron correctamente Restore, Build, Test, BenchmarkDotNet y publicación de informes.

**Resultado:** el alcance de implementación SAVE-01 presente en esta rama queda documentado como completo y validado dentro de sus límites. Esto no equivale a desplegar/cortar instalaciones legacy, integrar sistemas de mundo todavía inexistentes, fusionar la PR ni modificar main o Framework-multijuegos. La PR #96 permanece abierta en borrador hasta una decisión explícita de integración.
