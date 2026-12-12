# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** RobertDeva/Game-Logic-motor  
**Revisión de referencia:** `main` en `bfc6dc480bbc66705af3ac99dc913f88f91390fd` (11 de diciembre de 2026).  
**Actualización documental:** 12 de diciembre de 2026.  
**Alcance:** inventario completo del árbol de archivos y revisión dirigida de arquitectura, runtime headless, coordinación temporal, resolución de impactos, propiedad de datos, estadísticas derivadas, persistencia y pruebas. Esta auditoría no afirma haber inspeccionado línea por línea los 237 archivos del repositorio.

## 1. Dictamen ejecutivo

El repositorio ya no está en la fase de crear únicamente la solución y sus límites. Existe un núcleo lógico con varios subsistemas implementados e integrados: estadísticas derivadas, recursos de combate, cálculo y resolución de impactos, tiempo lógico, persistencia compartida, progresión del jugador, energías y Nemesis.

La arquitectura por capas se conserva. La mayor discrepancia documental se encuentra en documentos fundacionales que todavía describen como pendientes capacidades que posteriormente se implementaron, y en documentos de persistencia que conservan referencias a versiones anteriores del esquema compartido.

La CI más reciente de `main` corresponde al commit auditado y terminó correctamente: restore, build y test aprobados en el job `build-and-test`. No se registra aquí un número de pruebas porque la salida de ese workflow consultada no expone el recuento.

## 2. Estado de capacidades comprobado

| Área | Estado |
|---|---|
| .NET 8 / C# 12, solución y CI | Configurados; último workflow de main aprobado |
| Domain / Application / Infrastructure / Headless | Implementados; límites de referencias cubiertos por pruebas |
| Identidad, clases y atributos permanentes | Implementados |
| Estadísticas derivadas | 54 salidas tipadas, calculador y contratos implementados |
| Grafo de dependencias y caché selectiva | Implementados |
| Modificadores de atributos | Modelo declarativo implementado; evaluación/stacking pendiente |
| Vitalidad segmentada y Postura | Implementadas |
| Registro y composición de combatientes | Implementados para jugador, enemigos y jefes |
| Cálculo ofensivo y defensivo | Implementados |
| Afinidades energéticas | Implementadas |
| Resolución central de impactos | Implementada, con consumidores y outbox |
| Resonancia del Impacto y Deuda | Cálculo y aplicación integrados en impactos |
| Recuperación temporal | Implementada mediante reloj lógico y pasada temporal |
| Wallet de Almas | Implementada |
| Seis pools de energía del jugador | Modelo, servicio, persistencia y CAS implementados |
| Progresión de atributo | Commit conjunto con wallet, combate y energía cuando existe |
| Persistencia compartida | JSON v8; no equivale a guardado completo del mundo |
| Nemesis | Progresión, persistencia y presencia runtime process-local implementadas; host actor lifecycle pendiente |
| Acciones y condiciones | Contratos genéricos y validación de solicitudes implementados |
| Scheduler / máquina de estados de acciones | Pendientes |
| Movimiento, hitboxes y colisiones | Pendientes |
| Event Bus de producción | Pendiente; los sinks headless son adaptadores de observación |
| Guardado integral de partida y mundo | Pendiente |
| Coordinación multiinstancia/multiproceso | Pendiente |

## 3. Hallazgos documentales

### D-01 — Arquitectura fundacional desactualizada
**Severidad:** alta.  
**Evidencia:** `docs/architecture.md`.  
El documento afirmaba que las fórmulas de daño y Postura no estaban codificadas y que la fase inicial no implementaba mecánicas de combate o progresión. Eso ya no describe el repositorio. Se actualizó para separar capacidades implementadas de límites pendientes.

### D-02 — Auditoría con referencia histórica
**Severidad:** media.  
**Evidencia:** `docs/architecture-audit.md`.  
La revisión anterior apuntaba a un commit previo y mezclaba estados de PR históricos con el estado actual. Se actualizó la referencia y la matriz de capacidades; las cifras de pruebas históricas se dejaron fuera de la afirmación de CI actual.

### D-03 — Versiones de esquema inconsistentes
**Severidad:** alta.  
**Evidencia:** `docs/combat-temporal-runtime-integration.md`, `docs/player-character-persistence-v1.md`, `docs/soul-wallet-persistence-v1.md`.  
El documento compartido activo es v8. Algunos textos describían v5 o v6 como si fueran el esquema actual, o afirmaban que una migración escribía v7. Se aclaró que v5 es la versión histórica en la que se incorporó el checkpoint temporal; el documento compartido actual es v8. También se actualizaron las referencias de personaje y wallet.

### D-04 — Estado de acciones requiere vocabulario preciso
**Severidad:** media.  
**Evidencia:** `docs/actions-and-conditions-foundation.md`, `docs/combat-action-validation.md`, `ActionDefinition`, `CombatActionValidator`.  
Los contratos de acciones/condiciones y la validación de solicitudes sí están implementados. No equivalen a scheduler, ejecución de acciones, consumo de recursos, cancelación o máquina de estados. Los documentos de acciones se mantienen como fundación implementada con resolución/ejecución de acciones pendientes; no deben marcarse como totalmente ausentes ni como ciclo completo terminado.

### D-05 — Propiedad de datos no es interceptación universal
**Severidad:** media.  
**Evidencia:** `CurrentDataOwnershipCatalog`, `DataOwnershipGuard`, `CombatantRegistrationService`, `PlayerEnergyStateService`.  
El catálogo valida unicidad de propietarios y el guard verifica límites en rutas de escritura concretas. No intercepta automáticamente todas las mutaciones del proceso. La documentación conserva explícitamente esta limitación.

## 4. Hallazgos técnicos y riesgos que deben permanecer visibles

### T-01 — Atomicidad por impacto, no por lote
**Severidad:** alta.  
**Evidencia:** `HeadlessCombatRuntime.AdvanceAndProcess`, `CombatImpactResolutionCoordinator`, `CombatSimulationStepCoordinator`, `JsonCombatTemporalStateStore`.  
Cada impacto confirma su propio estado, ImpactId y outbox. Si un impacto posterior falla, los anteriores permanecen confirmados. El error del lote no significa que no se haya aplicado nada. No existe rollback global del lote.

### T-02 — El checkpoint de tiempo avanza antes de resolver impactos
**Severidad:** alta.  
**Evidencia:** `HeadlessCombatRuntime.AdvanceAndProcess`.  
El runtime persiste el nuevo instante lógico y avanza el reloj antes de invocar el procesamiento del lote. Si el lote falla, el checkpoint no se revierte automáticamente. El host debe reconocer el estado parcial y no reconstruir la operación suponiendo que el tiempo no avanzó.

### T-03 — La fase temporal es una segunda fase independiente
**Severidad:** media-alta.  
**Evidencia:** `CombatSimulationStepCoordinator.ProcessCurrentInstant`, `CombatTemporalCoordinator.ProcessElapsedTime`.  
La recuperación/descarga se ejecuta solo después de que el callback del lote devuelva éxito. La fase temporal prepara candidatos y confirma por combatiente; los conflictos se devuelven en el resumen. Un resultado exitoso de la pasada puede contener conflictos que requieren RetryTemporalPhase. El reintento no debe volver a resolver impactos.

### T-04 — Persistencia local de una sola instancia
**Severidad:** alta para despliegue distribuido; aceptable para el host actual.  
**Evidencia:** `JsonCombatTemporalStateStore.Persist`.  
La escritura usa archivo temporal, Flush al disco y reemplazo del destino. El lock/CAS pertenece a la instancia del almacén en un proceso; no coordina varias instancias o procesos. El documento completo se reescribe por mutación. No presentarlo como almacenamiento multiusuario/multiservidor.

### T-05 — Outbox al menos una vez
**Severidad:** media.  
**Evidencia:** documentación de resolución temporal y contratos de outbox.  
La persistencia evita aplicar dos veces el mismo impacto mediante ImpactId, pero la entrega de notificaciones es al menos una vez. Los sinks de producción deberán deduplicar duraderamente por ImpactId. Los sinks actuales de Headless son de observación en memoria, no un Event Bus de producción.

### T-06 — Nemesis: separación entre persistencia y presencia runtime
**Severidad:** media.  
**Evidencia:** `docs/nemesis-system.md`, coordinadores y repositorio JSON.  
El estado de progresión Nemesis se persiste; el registro de actor presente es process-local y debe reconstruirse al cargar actores. El host sigue siendo responsable de instanciación, ubicación, registro/desregistro y recuperación. No se debe describir el sistema como simulación autónoma del mundo ya terminada.

## 5. Correcciones documentales realizadas en esta actualización

- Se reescribió `docs/architecture.md` para describir la arquitectura actual.
- Se actualizó `docs/architecture-audit.md` con commit de referencia y matriz vigente.
- Se corrigieron las referencias de versión y migración en los documentos de integración temporal, persistencia del personaje y wallet.
- Se actualizó el README para distinguir el núcleo implementado de los sistemas aún pendientes y enlazar esta auditoría.
- Se añadió este informe como registro de hallazgos, riesgos y alcance de la revisión.

## 6. Pendientes técnicos priorizados

1. Definir un contrato de resultado parcial para lotes de impactos, que exponga los ImpactId confirmados y el estado del checkpoint.
2. Definir política explícita de reintento/recuperación cuando el lote falla después de uno o más impactos confirmados.
3. Aclarar y probar el comportamiento del paso cuando la fase temporal devuelve conflictos parciales.
4. Añadir sinks de producción duraderos con deduplicación de outbox.
5. Introducir persistencia con concurrencia entre instancias cuando el despliegue lo requiera.
6. Construir scheduler y máquina de estados de acciones sin mezclar sus responsabilidades con el coordinador de impactos.
7. Incorporar movimiento, geometría, hitboxes y consultas espaciales como adaptadores/servicios con contratos independientes.
8. Ampliar la propiedad de datos y el guard conforme se incorporen dominios reales.
9. Completar el guardado de personaje, dominios y mundo mediante propietarios y transacciones explícitas.

## 7. Alcance y limitaciones de esta auditoría

Se inspeccionó el árbol completo de archivos del commit indicado y se revisaron directamente los documentos y archivos de código relevantes para los hallazgos anteriores. No se realizó una revisión línea por línea de cada clase, fórmula matemática, perfil de contenido o prueba del repositorio. Tampoco se ejecutó localmente el conjunto de pruebas; la validación de compilación y pruebas se basa en el último workflow de GitHub Actions observado para el commit auditado.

Esta auditoría es una reconciliación documental y una revisión técnica dirigida. Los riesgos T-01 a T-06 son hallazgos para seguimiento, no cambios de comportamiento implementados en esta rama.
