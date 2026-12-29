# Integración autoritativa de combatientes — v1.0

**Estado:** composición y rehidratación integradas en `main` mediante PR #14; actualización de definiciones adjuntas y recursos con commit por revisión incorporada en PR #17. La CI .NET 8 de PR #17 completó Restore, Build y Tests correctamente (347/347 pruebas). **Nota actual:** la persistencia temporal JSON/SQLite mencionada más adelante describe la ruta legacy; el runtime modular SAVE-01 conserva en `.sav` solo la proyección player-owned Vitalidad/Postura y mantiene el resto del estado temporal del encuentro en memoria.
**Alcance:** jugador, enemigos y jefes; estadísticas derivadas, recursos iniciales, registro, rehidratación y creación de contextos de impacto.

## 1. Fuente de autoridad

La entidad propietaria sigue siendo la fuente de identidad y atributos:

- PlayerCharacter aporta el identificador estable, la clase permanente y los ocho atributos actuales del jugador.
- Los sistemas de contenido/encuentros aportan CombatantDefinition para enemigos y jefes: identidad, rol, atributos de cálculo, perfil de barras de Vitalidad, Postura y parámetros de Deuda de Impacto.
- DerivedStatisticsCalculator calcula las 54 estadísticas derivadas desde los atributos.
- DerivedStatisticsContractFactory proyecta el resultado en contratos tipados por subsistema.
- CombatantRegistrationService compone esa información con el estado temporal persistente.

No se crean copias mutables de los atributos del personaje dentro del almacén temporal. El almacén conserva los recursos actuales y metadatos temporales de combate; la definición de personaje/encuentro sigue siendo externa y autoritativa.

## 2. Definición de combatiente

CombatantDefinition representa los datos necesarios para incorporar una entidad a un encuentro:

- EntityId estable.
- CombatantRole (Player o Enemy; los jefes utilizan el perfil Enemy con varias barras).
- CharacterAttributes.
- Capacidad y tiempo de descarga de Deuda de Impacto, configurados explícitamente.
- Máximos opcionales de barras de Vitalidad.
- Máximo opcional de Postura.
- Indicadores contextuales de escudo, absorción de equipo y alineación de guardia.

CombatantDefinition.ForPlayer(PlayerCharacter, ...) crea la definición del jugador desde su identidad y atributos reales y rechaza un personaje retirado.

Los perfiles de enemigos y jefes se suministran desde contenido. No se fuerza el máximo de Vitalidad del jugador a los enemigos, ni se impone una cantidad universal de barras. Si no se declaran máximos de Vitalidad específicos, se usa una barra con el máximo derivado. Si se declara un perfil, cada valor define una barra independiente, permitiendo fases y barras múltiples.

La configuración de capacidad/tiempo de Deuda se exige explícitamente para evitar inventar parámetros de balance.

## 3. Creación de recursos

CombatantResourceFactory crea recursos iniciales con identificadores deterministas derivados del EntityId:

- Una o más barras de Vitalidad, todas inicialmente llenas.
- Una reserva independiente de Postura, inicialmente llena.
- Máximos derivados por defecto o configurados explícitamente por el perfil de encuentro.

La fábrica valida que exista al menos una barra y que cada máximo sea positivo. VitalityTrack conserva sus invariantes de barras ordenadas y CombatantResourceState conserva la separación Vitalidad/Postura.

PlayerCombatResourceFactory permanece disponible como adaptador específico anterior. El flujo general del runtime utiliza CombatantResourceFactory.

## 4. Registro y rehidratación

CombatantRegistrationService.Register:

1. Calcula estadísticas derivadas desde los atributos.
2. Construye contratos tipados.
3. Crea recursos iniciales desde el contrato y el perfil.
4. Crea CombatTemporalState con deuda inicial cero y el instante lógico actual.
5. Registra el estado en el almacén autoritativo.
6. Conserva la composición inmutable necesaria para crear contextos de impacto.

AttachRestored conecta una definición reconstruida desde el sistema propietario con un estado temporal ya cargado. No reinicia Vitalidad, Postura, Deuda, revisión ni instante. Rechaza perfiles incompatibles cuando no coinciden los contratos de recursos, la política de Deuda o los máximos de barras/Postura persistidos.

El almacén JSON sigue persistiendo el estado temporal. La identidad, atributos y contenido completo del personaje/encuentro deben rehidratarse desde el sistema de guardado de mundo/personajes y adjuntarse mediante AttachRestoredCombatant.

## 5. Contextos de impacto

HeadlessCombatRuntime.CreateImpactContext(EntityId) produce un contexto solo si:

- la definición autoritativa está adjunta;
- existe el estado temporal persistido;
- el combatiente participa actualmente en el encuentro.

El contexto reúne rol, atributos, contratos ofensivos/defensivos/de resonancia, recursos actuales, deuda, capacidad, tiempo de descarga y revisión vigente. Las estadísticas derivadas se calculan una vez al componer la definición y se conservan en una composición inmutable; no se recalculan en cada consulta.

Antes de resolver cada impacto, el runtime continúa refrescando los campos temporales desde el almacén, de modo que solicitudes creadas con snapshots previos no sobrescriban cambios secuenciales.

## 6. Ciclo de vida

- RegisterCombatant(CombatantDefinition) crea un combatiente nuevo.
- AttachRestoredCombatant(CombatantDefinition) reanuda la definición de una entidad cuyo estado temporal fue cargado.
- SetCombatantActive(id, false) conserva el estado, pero lo excluye del encuentro y de pases temporales.
- SetCombatantActive(id, true) reactiva el estado en el instante actual y avanza su revisión.
- CreateImpactContext(id) no permite crear contextos para entidades inactivas o sin definición adjunta.

La identidad persistente no se confunde con la participación temporal en un encuentro.

## 7. Actualización de una definición adjunta

`CombatantRegistrationService.UpdateDefinition` y `HeadlessCombatRuntime.UpdateCombatantDefinition` aceptan la nueva definición autoritativa y un `CombatantResourceState` con los valores actuales y máximos resultantes. El servicio valida que las barras de Vitalidad sean el sufijo permitido del perfil, que conserven sus identificadores y máximos configurados, y que Postura conserve su identificador y máximo. Después actualiza estadísticas de recursos y estado temporal en un único `TryCommit` con revisión esperada. Un conflicto no cambia el estado ni la composición adjunta.

El servicio no decide si una subida de atributo rellena Vitalidad, conserva el valor absoluto o conserva un porcentaje. El sistema propietario debe construir explícitamente la transición y suministrarla. Los cambios de política de Deuda o de rol no se permiten mediante esta operación.

## 8. Límites explícitos

Esta fase no implementa todavía:

- almacenamiento autoritativo completo de todos los datos de personaje, inventario, equipo y progresión;
- carga de perfiles de enemigo/jefe desde archivos de contenido validados;
- scheduler de acciones, cancelaciones o máquina de estados de acciones;
- hitboxes, movimiento, geometría o detección espacial;
- perfiles separados de balance/curvas de estadísticas para NPC y enemigos, si el diseño futuro los requiere;
- reservas runtime de Aura, Maná, Prana y energías superiores;
- Event Bus de producción ni deduplicación durable fuera del contrato outbox existente.

Los atributos suministrados a CombatantDefinition son la entrada actual del calculador general. Los máximos de Vitalidad/Postura de enemigos pueden configurarse por contenido sin alterar fórmulas de jugador ni las reglas de combate aprobadas.

## 9. Pruebas

Las pruebas de integración cubren creación de jugador desde PlayerCharacter, derivación de recursos desde atributos reales, registro de enemigo con perfil propio, registro de jefe con varias barras, rehidratación sin reinicializar recursos, rechazo de definiciones duplicadas y contextos sin definición, y rechazo de perfiles restaurados incompatibles.
