# Integración temporal del combate — Mythical Exodus

**Estado de referencia:** runtime headless, scheduler, procesamiento temporal, resolución de impactos, outbox y geometría de combate integrados parcialmente. La persistencia SQLite del estado de partida está disponible mediante slots; el constructor JSON anterior permanece por compatibilidad.

## 1. Composición del host

HeadlessCombatRuntime compone el reloj lógico, cálculo, resolución central de impactos, coordinador temporal, paso de simulación, registro autoritativo de combatientes, scheduler y servicios espaciales. Todos los participantes de un runtime comparten el estado temporal y el reloj lógico del host.

La persistencia puede abrirse mediante SQLite con database path y slot ID. El constructor JSON existente permanece disponible para compatibilidad y escenarios heredados. El llamador suministra una frecuencia positiva de ticks por segundo; las reglas no consultan el reloj de pared.

## 2. Checkpoint y restauración

El documento versionado de guardado conserva CurrentTick y TicksPerSecond, recursos temporales de combatientes, impactos comprometidos, outbox y los dominios de personaje, wallet y energía actualmente incorporados.

SQLite almacena el documento versionado completo como payload por slot. El serializer y las migraciones JSON históricas (esquemas 1–8) se reutilizan dentro del payload; el JSON heredado puede importarse a un slot nuevo sin modificar ni eliminar el archivo original. JSON authored/static sigue siendo contenido y no se importa al almacén de partidas.

- Cada avance actualiza el checkpoint global antes de resolver el lote.
- Al reiniciar, el reloj comienza en el checkpoint global aunque no haya combatientes activos.
- El checkpoint es monotónico y la frecuencia queda ligada al documento de guardado.
- SQLite utiliza transacciones y compare-and-swap por revisión de slot. Una instancia obsoleta recibe conflicto explícito; no sobrescribe silenciosamente el estado más reciente.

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

El orden temporal conserva el checkpoint lógico antes de la resolución de impactos y la pasada de recuperación/descarga después del procesamiento correcto del lote. El llamador mantiene el orden determinista del lote y aporta los datos autoritativos de atributos, defensa, ofensiva y equipo.

RetryTemporalPhase reintenta exclusivamente la fase temporal; no vuelve a resolver impactos ya comprometidos.

## 5. Atomicidad de impactos y outbox

Cada solicitud tiene un ImpactId estable. El almacén valida revisiones de participantes y confirma de forma atómica por impacto los recursos, Deuda, revisiones, ImpactId, resultado y actualización de outbox.

La entrega de outbox es al menos una vez. RetryImpactOutbox reintenta notificaciones sin aplicar daño otra vez. Los consumidores externos necesitan deduplicación durable por ImpactId.

La atomicidad es por impacto, no por lote completo. Si un impacto posterior falla, los anteriores ya confirmados permanecen confirmados. El error del lote no significa que nada haya sido aplicado.

## 6. Persistencia y límites

- SQLite mantiene múltiples slots, transacciones, WAL, foreign keys, busy timeout y compare-and-swap por revisión.
- El payload del slot conserva el documento de guardado versionado; no se han dividido los dominios en tablas autoritativas independientes.
- El estado espacial runtime todavía no está incluido en el contrato de guardado.
- El guardado no incluye aún todos los dominios de personaje ni el estado completo del mundo.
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
