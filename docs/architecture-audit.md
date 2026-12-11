# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** RobertDeva/Game-Logic-motor  
**Alcance:** estado comprobado del código en la rama de integración de combatientes autoritativos. Esta auditoría distingue infraestructura implementada de sistemas jugables que todavía no existen.

## 1. Resultado ejecutivo

La solución mantiene cuatro proyectos principales: Domain, Application, Infrastructure y Headless, además del proyecto de pruebas.

El núcleo puede crear perfiles de combate de jugador, enemigos y jefes; derivar estadísticas; inicializar recursos segmentados; registrar y rehidratar estado temporal; crear contextos de impacto; resolver impactos de forma centralizada; persistir el estado temporal; y procesar recuperación/Deuda mediante tiempo lógico.

Esto no equivale todavía a un juego completo ni a una máquina de estados de acciones. Siguen pendientes el scheduler, el ciclo de acciones, cancelaciones, hitboxes y geometría, movimiento, efectos periódicos, eventos de mundo y persistencia completa del mundo/personajes.

## 2. Estado comprobado

| Área | Estado |
|---|---|
| Solución .NET 8 / C# 12 y CI | Configuradas; CI valida la rama antes de fusionar |
| Identidad, errores y resultados tipados | Implementados |
| Ciclo de vida técnico de entidades | Implementado |
| Atributos primarios 1–99 y clases permanentes del jugador | Implementados |
| Estadísticas derivadas | Implementadas; 54 salidas tipadas y contratos de consumidor |
| Recursos acotados | Implementados |
| Vitalidad segmentada y Postura independiente | Implementadas |
| Creación autoritativa de combatientes | Integrada en la rama: jugador desde PlayerCharacter, enemigos/jefes desde CombatantDefinition |
| Perfiles multi-barra | Soportados mediante máximos de Vitalidad declarados por perfil |
| Contextos de impacto autoritativos | Generados desde definición adjunta y estado temporal actual |
| Rehidratación de perfiles | Adjunta definiciones reconstruidas al estado temporal persistido sin reinicializar recursos |
| Cálculo ofensivo y defensivo | Integrados en CombatImpactResolutionCoordinator |
| Afinidades energéticas | Integradas por componente cuando se declaran ambas energías |
| Resonancia, presión y aplicación de impactos | Integradas en el pipeline central |
| Recuperación temporal de Postura y descarga de Deuda | Coordinadas por reloj lógico y estado persistente |
| Persistencia temporal JSON | Implementada con esquema v5, checkpoint global y compatibilidad anterior |
| Atomicidad por impacto y outbox | Implementadas; entrega al menos una vez |
| Host headless | Compuesto con reloj, store, consumidores y coordinadores |
| Scheduler de acciones | Pendiente |
| Máquina de estados/cancelaciones de acciones | Pendiente |
| Lote global atómico de impactos por paso | Pendiente; atomicidad actual por impacto |
| Hitboxes, colisiones y consultas geométricas | Pendientes |
| Movimiento, esquiva y salto espaciales | Pendientes |
| Efectos periódicos y postacciones | Pendientes |
| Event Bus de producción | Pendiente; sinks headless son de observación |
| Guardado completo de personajes, inventario, equipo y mundo | Pendiente; el store actual es temporal de combate |
| Cargador validado de perfiles de enemigos/jefes | Pendiente |
| Reservas runtime de Aura, Maná, Prana y energías superiores | Pendientes |

## 3. Integración autoritativa de combatientes

CombatantDefinition representa la información de entrada de un combatiente. Para el jugador puede crearse desde PlayerCharacter; para enemigos y jefes la definición llega desde contenido/encuentros. CombatantRegistrationService:

1. Calcula las estadísticas derivadas una vez por perfil.
2. Proyecta contratos tipados.
3. Inicializa barras de Vitalidad y Postura mediante CombatantResourceFactory.
4. Registra CombatTemporalState en el almacén con el instante lógico actual.
5. Conserva la composición inmutable usada para crear contextos de impacto.
6. Adjunta perfiles reconstruidos al estado temporal cargado y valida que estadísticas, máximos y política de Deuda coincidan.

El store temporal no es propietario de atributos permanentes ni de la definición de contenido. Al cargar una partida, el guardado de personajes/mundo debe reconstruir las definiciones y el host debe adjuntarlas mediante AttachRestoredCombatant.

## 4. Arquitectura y dependencias

- **Domain:** entidades, objetos de valor, invariantes, estadísticas y reglas puras.
- **Application:** definiciones de combatientes, composición autoritativa, casos de uso y coordinación.
- **Infrastructure:** adaptadores de persistencia.
- **Headless:** composición y ejecución reproducible.

~~~~text
Headless ─────► Application ─────► Domain
    │                ▲
    └────► Infrastructure ───────► Domain
~~~~

No introducir ECS, event sourcing, un Event Bus global, framework DI complejo ni scripting hasta que las pruebas y necesidades reales lo justifiquen.

## 5. Estado de la arquitectura de datos

La PR #15 incorpora el catálogo de propiedad y el grafo de dependencias; la PR #16 añade cálculo selectivo y caché por entidad (CI 345/345). La PR #17 incorpora actualización revisionada de definiciones adjuntas (CI 347/347). Las PR #18 y #19 añaden persistencia del personaje y un documento compartido v6 para personaje+combate (CI 353/353 y 356/356). La PR #20 incorpora la transacción atómica de atributos permanentes y estado de combate (CI 357/357). La PR #21 añade el catálogo versionado de perfiles de combatientes (CI 363/363), sin incorporar valores de balance. La PR #22 incorpora guard runtime y pruebas de encapsulación para los propietarios actuales (CI 366/366).

`CombatantRegistrationService.UpdatePlayerAndCombatant` valida el perfil y el estado de recursos explícito, y `IGameSaveTransactionStore` confirma ambos dominios en una única escritura. Si cualquiera de los snapshots esperados está obsoleto, no se compromete ninguno. El coste de Almas aún no forma parte de la transacción porque no existe todavía un dominio de wallet/progresión económica implementado.

El catálogo de propiedad sigue siendo un manifiesto arquitectónico, pero `DataOwnershipGuard` ya valida los propietarios usados por `CombatantRegistrationService` y las pruebas comprueban la ausencia de setters públicos en los objetos autoritativos actuales. Todavía no intercepta todas las escrituras ni cubre dominios futuros. El guardado compartido conserva personaje y combate, pero no el resto del mundo.

## 6. Próximas fases recomendadas

1. Conectar propiedad a límites de escritura y repositorios de los dominios existentes.
2. Incorporar saldo/coste de Almas al caso de progresión y a la transacción atómica, respetando la curva aprobada sin recalibrarla.
3. Aprobar política de composición de modificadores. El modelo de descripciones y su colección independiente existen (PR #23); no hay evaluador ni reglas de stacking hasta que se definan funcionalmente.
4. Extender snapshots y persistencia a los dominios de personaje que ya existan: energías, habilidades, inventario, equipo y efectos.
5. Extender el coordinador transaccional a todos los participantes de una operación compuesta, sin imponer una transacción global a todo el juego.
6. Extender el catálogo versionado de contenido, que ya valida perfiles de entrada al combate (PR #21), a armas, equipo, habilidades, efectos y demás tipos de contenido cuando sus modelos existan.
7. Después, continuar con scheduler determinista, máquina de estados de acciones, efectos temporizados, resolución espacial y ciclo de mundo.

Cada fase debe preservar las reglas de combate aprobadas y añadir pruebas unitarias e integración headless antes de depender de ella.

## 6. Límites de la infraestructura actual

- Atomicidad por impacto, no por lote completo de un paso.
- Outbox con entrega al menos una vez; los sinks de producción necesitan idempotencia duradera.
- Store JSON de una instancia/proceso; cada mutación reescribe el documento.
- Las definiciones de combatiente se conservan en memoria en CombatantRegistrationService; después de reiniciar deben reconstruirse desde el guardado propietario y adjuntarse.
- Los máximos configurados de enemigos/jefes son datos de perfil; aún no existe pipeline de contenido versionado/validado para cargarlos.
