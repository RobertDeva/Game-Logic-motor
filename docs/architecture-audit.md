# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** `RobertDeva/Game-Logic-motor`  
**Rama revisada:** `main`  
**Commit de referencia:** `0633c3e990209eefd3692a0ecfcebe92df2fedd0` (posterior a PR #79; PR #78 y #79 integradas)  
**Fecha de revisión:** 13 de diciembre de 2026  
**Alcance:** revisión dirigida de documentación, arquitectura, persistencia, runtime headless, combate espacial/geométrico, tracks de espada larga, choques entre armas, integración de dos jugadores, campaña integrada y CI. No es una auditoría línea por línea de todo el repositorio.

## 1. Dictamen ejecutivo

El núcleo lógico ha avanzado desde scheduler y movimiento raíz hacia una primera cadena de combate que combina acciones temporales, movimiento, geometría, contacto, defensa y consecuencias. La arquitectura por capas sigue separando reglas, coordinación, adaptadores y host headless.

La evidencia más importante es diferenciada: PR #73 valida integración runtime de choque arma-arma; PR #74 valida un intercambio corto de dos jugadores cuyo primer impacto usa contacto geométrico arma-cuerpo y cuyo contraataque posterior utiliza la ruta de impacto programado; PR #77 añade cuatro escenarios integrados para jefes, Muertebendita/Nemesis, derrota/resurrección y procesamiento ordenado de 32 impactos con outbox.

La persistencia de partidas utiliza SQLite con slots e importación de JSON legado mediante PR #72. El JSON sigue siendo válido para contenido authored/static. PR #78 integra retención diagnóstica acotada del sink headless: historial de 256 resultados y deduplicación de IDs limitada a impactos pendientes de ACK durable.

**Dictamen:** el sistema de combate tiene una base funcional y varias integraciones reales, pero todavía no constituye un ciclo de combate completo de principio a fin ni cubre todos los comportamientos diseñados para Mythical Exodus.

## 2. Matriz de capacidades comprobadas

| Área | Estado en el commit de referencia |
|---|---|
| .NET 8 / C# 12, capas Domain/Application/Infrastructure/Headless | Implementadas; fronteras de ensamblado cubiertas por pruebas |
| Identidad, clases y atributos permanentes | Implementados |
| Estadísticas derivadas | 54 salidas tipadas, contribuciones trazables, grafo y caché selectiva |
| Vitalidad segmentada y Postura | Implementadas |
| Cálculo ofensivo/defensivo, afinidades y Resonancia/Deuda | Integrados en la resolución central de impactos |
| Wallet de Almas y seis pools de energía | Servicios/modelos y persistencia según sus contratos |
| Progresión transaccional | Integrada con los snapshots de personaje, wallet y combate; energía cuando su snapshot está presente |
| Acciones, condiciones y líneas temporales | Implementadas |
| Scheduler por encuentro | Implementado; concurrencia, colas y cancelaciones por perfiles/ventanas explícitas |
| Entrada normalizada y Block | Router conectado al scheduler; intent de Block se transporta y evalúa en la ruta programada |
| Movimiento espacial | Estado espacial decimal, orientación planar y perfiles root motion deterministas integrados |
| Geometría arma-cuerpo | Implementada en los componentes de mapas, consultas/contactos y barridos; hay prueba runtime de impacto geométrico en PR #74 |
| Geometría arma-arma | Detector/contacto cinemático y perfiles implementados; integración runtime de choque probada en PR #73 |
| Muestreo adaptativo de barrido | Implementado para desplazamiento rápido y movimiento relativo; límite configurado de subdivisiones y fallo explícito al excederlo |
| Catálogo de espada larga | 32 acciones; 1,354 keyframes exactos a 60 Hz; contenido validado |
| Resolución de choque entre armas | Implementada con clasificación de leverage/velocidad y resultados acotados; no crea impulso, daño, desarme ni bind persistente |
| Bloqueo y presión de Postura | Integrados; PR #74 valida bloqueo mantenido, Vitalidad sin daño y presión de Postura |
| Jefes | Estado de fases implementado; PR #77 prueba transiciones authored hasta derrota, no orquesta por sí sola un encuentro visual completo |
| Muertebendita y Nemesis | Coordinadores implementados; PR #77 valida cadena de ejecuciones y retiro de registro Nemesis |
| Derrota y resurrección | Estados/coordinadores implementados; PR #77 valida derrota, resurrección y promoción posterior del mismo registro Nemesis |
| Procesamiento de impactos y outbox | Implementados; PR #77 valida lote ordenado de 32 impactos y ausencia de duplicación al reintentar outbox |
| Persistencia de partidas | SQLite con slots, transacciones, control de revisión e importación JSON legado; no es guardado integral del mundo |
| Contenido authored/static | Catálogos JSON, incluidos perfiles, artes y tracks de movimiento |
| Retención acotada de historial del sink headless | **Integrada en main** mediante PR #78; historial de 256 resultados y liberación de IDs tras ACK durable |
| Guardado espacial y del mundo completo | Pendientes |
| Event Bus de producción | Pendiente; los sinks headless no lo sustituyen |
| Encuentro integral de combate prolongado | Pendiente de validación |
| Locomoción libre, esquiva/salto espaciales completos y mezcla de root motion | Pendientes |
| Efectos de estado, contraataques contextuales y repertorios marciales completos | Pendientes o parciales según el contrato específico |

## 3. Evidencia de integración y límites

### PR #73 — choque arma-arma en runtime
Dos tracks de poses activos son procesados por el runtime espacial y el contacto se entrega al resolvedor de choques. Esto prueba la ruta de contacto y clasificación del choque; no demuestra bind persistente ni movimiento/impulso de combatientes.

### PR #74 — intercambio entre dos jugadores
La prueba programa un ataque con track y geometría arma-cuerpo contra una zona corporal. El defensor mantiene Block; se valida contacto, ausencia de daño a Vitalidad y presión de Postura. Al liberar el input, el bloqueo comprometido completa su ciclo y el contraataque queda encolado. El contraataque posterior causa daño por la ruta de impacto programado. **No describir el segundo impacto como un segundo barrido geométrico.** La prueba es un intercambio corto, no un duelo completo.

### PR #77 — campaña integrada
Cuatro escenarios conectan:
1. Consumo de barras de Vitalidad y transiciones authored de fases de jefe hasta derrota.
2. Cadena de ejecuciones sobre enemigo resistente y retiro del registro Nemesis.
3. Derrota del jugador, resurrección voluntaria y promoción del mismo registro Nemesis tras otra derrota.
4. Procesamiento de 32 impactos en un lote ordenado, publicación por outbox y reintento sin duplicar efectos.

Estos escenarios prueban integraciones concretas. No equivalen a los diez escenarios propuestos en la matriz histórica ni a una simulación completa de campaña.

## 4. Persistencia y consistencia

- SQLite es el almacenamiento persistente de partidas con múltiples slots.
- Se mantiene importación de JSON legado; los catálogos authored/static permanecen JSON.
- La persistencia abarca los dominios incorporados, no todos los sistemas del personaje ni el mundo completo.
- El estado espacial runtime no está incluido todavía en el guardado.
- No afirmar sincronización cloud, coordinación distribuida o bloqueo multiproceso general.
- La atomicidad de impactos es por impacto individual, no por lote global.
- El checkpoint lógico avanza antes de resolver el lote; la fase temporal puede reintentarse separadamente.
- La outbox entrega al menos una vez. El almacén temporal conserva la idempotencia durable del commit; los consumidores externos necesitan deduplicación durable.

## 5. Ciclo de vida y retención de memoria

En el baseline `main`, el sink headless aplica retención diagnóstica limitada y deduplicación de IDs mientras el impacto permanece pendiente de ACK durable. PR #78 implementa:
- historial diagnóstico de los 256 resultados más recientes;
- deduplicación de IDs únicamente mientras los impactos están pendientes de ACK;
- liberación del ID tras confirmación durable de la outbox;
- prueba de publicación de 300 impactos.

PR #78 está integrada. La CI de la PR (#720) y la ejecución post-merge de `main` (#723) terminaron con éxito; Restore, Build, Test, benchmarks y publicación de informes completados.

## 6. Riesgos y límites que deben permanecer visibles

- No afirmar que toda ruta de impacto es geométrica: distinguir candidatos programados de contactos generados por geometría.
- No afirmar que ambos impactos de PR #74 usaron barrido geométrico.
- No atribuir al choque de armas daño, impulso, desarme, stun o bind persistente.
- No confundir tracks lógicos con animación visual reproducida.
- No confundir el estado de fases de jefe con una orquestación completa del encuentro.
- No presentar los cuatro escenarios de PR #77 como la campaña de diez escenarios completa.
- No presentar SQLite como guardado integral del mundo.
- No confundir retención diagnóstica acotada con persistencia histórica ilimitada ni con un Event Bus de producción.
- No presentar sinks headless como Event Bus de producción.

## 7. Próxima secuencia recomendada

1. Ampliar pruebas de ciclo de vida y estrés para validar retención, idempotencia y liberación de memoria bajo cargas sostenidas.
2. Diseñar pruebas de combate prolongado que conecten repetición de acciones, contactos, defensa, recuperación de Postura, derrota y continuidad.
3. Ampliar la integración de geometría a más rutas y escenarios simultáneos, manteniendo explícita la procedencia geométrica de cada impacto.
4. Definir contratos de movimiento corporal, locomoción, esquiva/salto y mezcla de root motion.
5. Formalizar continuaciones de contacto/bind y sus transiciones sin sobrecargar el resolvedor actual de choques.
6. Completar contratos comunes de artes marciales y validar cada repertorio con los tracks que el motor puede ejecutar.
7. Extender pruebas de estrés y profiling antes de aumentar la escala del mundo.

Cada incremento debe añadir pruebas del comportamiento nuevo, conservar los límites aprobados y pasar CI antes de integrarse.


## Supplement — SAVE-01 en la rama de trabajo (17 de diciembre de 2026)

La auditoría anterior describe deliberadamente el baseline de `main` del 13 de diciembre de 2026. No debe utilizarse como descripción del estado posterior de la rama de trabajo. En `feature/headless-combat-encounter-restart-v1`, PR #96 añade la integración modular SAVE-01:

- El runtime headless puede componerse con `JsonFileSaveTransactionStore`, `JsonPlayerSaveStateStore`, `ModularPlayerCombatRuntimeStore` e `InMemoryCombatTemporalStateStore`.
- El snapshot `.sav` contiene personajes, wallets de Almas, energías y supervivencia player-owned (Vitalidad/Postura), confirmados en un único snapshot completo con CAS.
- El estado temporal restante del encuentro vive en memoria; enemigos, ledger/outbox, scheduler, acciones, geometría, reloj y checkpoints operativos no se exportan ni se restauran.
- La progresión transaccional modular solo se admite en un límite de descanso autorizado. La operación comprueba el snapshot temporal esperado antes del commit durable; la transición temporal posterior se serializa bajo el gate compartido del runtime.
- El importador legacy JSON/SQLite es explícito, unidireccional y no altera la fuente. Las pruebas de schemas v1-v9 usan fixtures generados, no archivos archivados reales.

**Estado de PR #96:** abierta, en borrador y sin fusionar. Los workflows push y pull_request del commit de código/pruebas `3d1bf9284c10bea542fd3831d69bbccefab2e803` completaron Restore, Build y Test correctamente; BenchmarkDotNet y la publicación de informes también finalizaron correctamente en ambos workflows. Los commits posteriores incluidos en esta rama son ajustes documentales.

**Límites que siguen abiertos:** hechos autoritativos reales del mundo proporcionados por el host; persistencia completa del mundo y rollback espacial de enemigos; validación del cutover con archivos legacy reales disponibles; cutover respaldado por instalación. Estas limitaciones no invalidan la implementación modular SAVE-01 de esta rama, pero impiden afirmar que exista persistencia completa del mundo o que el despliegue legacy haya finalizado.
