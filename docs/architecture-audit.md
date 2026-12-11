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

La PR #15 fusionada en `main` incorpora un catálogo de propiedad para las fuentes autoritativas existentes y un grafo de dependencias derivadas. La PR #16 añade `CalculateSelected` y `DerivedStatisticsProjectionCache`: los valores no afectados se conservan y solo se recalculan las salidas invalidadas y sus prerrequisitos. La CI de la PR #16 aprobó 345/345 pruebas. El detalle y los límites están en [authoritative-data-and-derived-dependencies-v1.md](authoritative-data-and-derived-dependencies-v1.md).

La caché se usa al componer/rehidratar perfiles de combate. `UpdateDefinition` ya permite cambiar una definición adjunta con un estado de recursos explícito y commit por revisión (PR #17, CI 347/347). Falta integrar el comando de progresión de `PlayerCharacter` y el coste de Almas en esa operación. El catálogo sigue siendo una declaración de arquitectura y aún no intercepta todas las escrituras.

## 6. Próximas fases recomendadas

1. Conectar propiedad a límites de escritura y repositorios de los dominios existentes; la persistencia JSON v1 del núcleo de `PlayerCharacter` está implementada (PR #18) y el host headless ya usa un documento compartido v6 para personaje y estado temporal de combate (PR #19, CI 356/356); aún no es el guardado integral del mundo.
2. Conectar los cambios autoritativos de atributos de un personaje ya adjunto con la caché y definir la transición de máximos/valores actuales de recursos.
3. Diseñar composición de equipo y efectos sin inventar políticas de modificadores.
4. Coordinar modelo integral del personaje y persistencia versionada/restaurable.
5. Añadir consistencia y coordinación transaccional multicomponente.
6. Incorporar cargador de contenido versionado y validado.
7. Después, continuar con scheduler determinista, máquina de estados de acciones, efectos temporizados, resolución espacial y ciclo de mundo.

Cada fase debe preservar las reglas de combate aprobadas y añadir pruebas unitarias e integración headless antes de depender de ella.

## 6. Límites de la infraestructura actual

- Atomicidad por impacto, no por lote completo de un paso.
- Outbox con entrega al menos una vez; los sinks de producción necesitan idempotencia duradera.
- Store JSON de una instancia/proceso; cada mutación reescribe el documento.
- Las definiciones de combatiente se conservan en memoria en CombatantRegistrationService; después de reiniciar deben reconstruirse desde el guardado propietario y adjuntarse.
- Los máximos configurados de enemigos/jefes son datos de perfil; aún no existe pipeline de contenido versionado/validado para cargarlos.
