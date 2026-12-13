# Integración temporal del combate — Mythical Exodus

**Estado:** host headless, persistencia temporal, resolución de impactos, outbox, registro autoritativo de combatientes y scheduler de acciones implementados. La ruta programada valida las ventanas activas de hitbox. La geometría física, la conexión de entradas al scheduler y el ciclo completo del mundo siguen pendientes.

## 1. Composición real del host

HeadlessCombatRuntime compone JsonCombatTemporalStateStore, ManualGameClock, CalculationCoordinator y sus consumidores, CombatImpactResolutionCoordinator, CombatTemporalCoordinator, CombatSimulationStepCoordinator y CombatantRegistrationService. Todos comparten el mismo almacén temporal y el reloj lógico del host.

El llamador suministra una frecuencia positiva de ticks por segundo. El runtime no consulta el reloj de pared para reglas de juego.

## 2. Checkpoint y restauración del tiempo

El documento JSON compartido activo usa esquema v8. Incluye el checkpoint global `CurrentTick` y `TicksPerSecond`, además de los dominios incorporados posteriormente (personajes, wallets y estado runtime de energías). Los datos temporales de combate conservan el último tick procesado de cada combatiente.

- Cada avance actualiza el checkpoint global antes de resolver el lote.
- Al reiniciar, el reloj comienza en el checkpoint global aunque no haya combatientes activos.
- Las migraciones históricas de los esquemas anteriores se conservan; la versión activa del documento compartido no es v5, sino v8.
- El checkpoint es monotónico y la frecuencia queda ligada al archivo de guardado.
- Las capacidades de impactos comprometidos y outbox se incorporaron en versiones posteriores a los primeros esquemas.

## 3. Ciclo de vida y registro autoritativo

Hay dos niveles de entrada:

- RegisterCombatant(CombatTemporalState) es el punto de bajo nivel para escenarios y adaptadores que ya construyeron el estado temporal.
- RegisterCombatant(CombatantDefinition) es el camino autoritativo normal: deriva estadísticas, construye recursos y registra la entidad en el instante lógico actual.
- AttachRestoredCombatant(CombatantDefinition) adjunta la definición reconstruida desde el guardado de personajes/encuentros a un estado temporal que el store ya restauró. No reinicializa recursos.
- SetCombatantActive(id, false) conserva el estado pero lo excluye del encuentro.
- SetCombatantActive(id, true) reactiva el estado en el instante actual y actualiza la revisión.

CombatantDefinition.ForPlayer(PlayerCharacter, ...) toma la identidad y los atributos actuales del jugador. Para enemigos y jefes, la capa de contenido suministra rol, atributos usados por el calculador, máximos de Vitalidad por barra, máximo de Postura y política de Deuda. Un jefe usa CombatantRole.Enemy y un perfil de varias barras; no se introduce un rol nuevo que cambie la semántica existente.

CombatantResourceFactory usa máximos derivados cuando el perfil no especifica barras. Los perfiles explícitos permiten que enemigos y jefes mantengan sus propias escalas de Vitalidad. La capacidad y el tiempo de Deuda son obligatorios en la definición para no fijar balance no aprobado.

CreateImpactContext(entityId) genera un contexto solo para una entidad activa cuya definición esté adjunta. Reúne atributos, rol, contratos ofensivos/defensivos/de resonancia, recursos actuales, deuda y revisión. Las estadísticas derivadas se calculan al componer el perfil y se reutilizan; el estado temporal se lee de nuevo al solicitar cada contexto.

Después de reiniciar, el host debe reconstruir las definiciones desde el guardado autoritativo de personajes/contenido y llamar AttachRestoredCombatant para cada entidad que vaya a participar. El archivo temporal de combate no pretende ser el guardado completo del mundo.

## 4. Procesamiento de un paso lógico

El runtime ofrece dos rutas relevantes:

- `AdvanceAndProcess`: ruta de bajo nivel para lotes cuyos contactos ya fueron validados por el llamador.
- `AdvanceAndProcessScheduled`: ruta de gameplay para candidatos vinculados a una instancia de acción; valida propiedad/rol, tipo de acción/categoría y ventana activa de hitbox antes de resolver el impacto.

El scheduler y el reloj lógico avanzan dentro del host. La ruta programada no determina por sí misma si hubo contacto geométrico.

El método valida que el avance sea positivo y que los participantes estén activos; avanza el reloj y persiste el checkpoint; resuelve las solicitudes en el orden determinista suministrado refrescando recursos, deuda y revisión desde el almacén antes de cada impacto; y solo después de completar correctamente el lote ejecuta una vez recuperación de Postura y descarga de Deuda.

El llamador sigue siendo responsable de construir el lote completo y mantener un orden determinista. El runtime refresca datos temporales; atributos, defensa, ofensiva, equipo y demás datos derivados deben proceder de la definición autoritativa adjunta.

RetryTemporalPhase reintenta exclusivamente la fase temporal y nunca vuelve a resolver impactos ya comprometidos.

## 5. Atomicidad de impactos y outbox

Cada solicitud tiene un ImpactId estable. El almacén valida las revisiones de todos los participantes afectados antes de modificar cualquiera y persiste en una operación atómica los recursos y Deuda de Impacto, revisiones, ImpactId comprometido, resultado y actualizaciones pendientes de elegibilidad en outbox.

La entrega de outbox es al menos una vez. Si un consumidor falla, RetryImpactOutbox reintenta la notificación sin aplicar daño otra vez. Los sinks de producción deben deduplicar duraderamente por ImpactId.

La atomicidad es por impacto, no por lote completo. Si un impacto posterior falla, los anteriores ya permanecen comprometidos.

## 6. Límites que permanecen abiertos

1. La entrada de ataque y el interpretador de `Block` todavía no están conectados de extremo a extremo al scheduler.
2. La ruta programada valida la ventana temporal de hitbox, pero no implementa hitboxes físicas, consultas barridas ni contacto geométrico.
3. No se implementan movimiento raíz, estado espacial autoritativo, esquiva/salto físicos ni empuje COMBAT-006.
4. El guardado compartido no contiene el modelo completo de equipo, inventario, progresión de habilidades ni contenido del mundo. El sistema propietario debe reconstruir y adjuntar las definiciones necesarias al cargar.
5. Los perfiles de enemigos/jefes se suministran como definiciones de Application; los perfiles finales de encuentros y la integración de contenido del mundo siguen siendo trabajo posterior.
6. La atomicidad es por impacto, no por lote completo.
7. El adaptador JSON coordina una sola instancia del proceso y reescribe el documento completo por mutación; es persistencia durable de referencia, no almacenamiento final para un mundo de gran escala.
8. Los sinks headless son adaptadores de observación en memoria, no el Event Bus de producción.

## 7. Criterio de cierre de la integración autoritativa

La fase queda cubierta cuando las pruebas verifican que jugador, enemigo y jefe pueden ser definidos, registrados, consultados, desactivados, reactivados y rehidratados sin reinicializar su estado temporal; que los contextos se crean desde datos derivados y recursos actuales; y que el runtime conserva las garantías previas de impactos y reloj.


## Addendum de reconciliación — 13 de diciembre de 2026

Las secciones de estado y límites anteriores son históricas y no describen ya todo el código actual. La implementación posterior incorpora:

- `CombatSpatialSimulation` con snapshots anterior/actual y aplicación determinista de root motion.
- Scheduler de entradas de combate y lectura contextual de la intención de bloqueo normal/perfecto en el runtime.
- Rutas programadas de geometría arma-cuerpo, barrido entre snapshots, ledger de impacto y rearme por separación.
- Detector de evidencia de choque arma-contra-arma y submuestreo adaptativo para desplazamientos rápidos.
- Broad phase conservadora de entidades y formas antes de las consultas narrow phase.

Estas incorporaciones no equivalen a un sistema completo de colisión del mundo: no resuelven suelo/obstáculos, no reconstruyen curvas angulares no authored, no generan perfiles corporales ausentes y no definen consecuencias físicas del choque entre armas. La atomicidad del almacén sigue siendo por impacto, no por lote completo.
