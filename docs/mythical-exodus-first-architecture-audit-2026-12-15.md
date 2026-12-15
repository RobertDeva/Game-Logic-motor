# Auditoría técnica inicial para consolidar Mythical Exodus antes de Framework Multijuegos

**Fecha:** 15 de diciembre de 2026  
**Repositorio:** `RobertDeva/Game-Logic-motor`  
**Rama auditada:** `main`  
**Commit auditado:** `1ebb1e21a7c0b98154de1e40bffe0a05a2ad0f68`  
**Rama de trabajo de esta auditoría:** `architecture/mythical-exodus-first-audit-v1`  
**Alcance:** inventario dirigido de cálculos, contratos, acciones, condiciones, scheduler, entrada de comandos, runtime headless, pruebas y fronteras entre ensamblados. No es una revisión línea por línea de los 381 elementos del árbol del repositorio.

## 1. Decisión de secuencia que gobierna esta iniciativa

La arquitectura nueva debe funcionar primero dentro de **Mythical Exodus**. No se extraerá ni se declarará reutilizable en Framework Multijuegos un mecanismo que todavía no haya demostrado funcionar en el juego.

Por tanto, la secuencia operativa queda ajustada respecto al orden preliminar del plan:

1. Auditar y consolidar el estado actual de Mythical Exodus.
2. Reconciliar las especificaciones y documentar las brechas reales.
3. Implementar y probar los ajustes en Game-Logic-motor, integrados con el runtime de Mythical Exodus.
4. Validar el comportamiento del juego y conservar las implementaciones existentes que ya funcionan.
5. Solo después de superar esa validación, extraer los mecanismos verdaderamente genéricos hacia Framework Multijuegos.

Esta prioridad no cambia el objetivo final del framework; evita generalizar prematuramente y convierte Mythical Exodus en la primera implementación de referencia real.

## 2. Estado del repositorio y validación de CI

- `main` apunta al commit `1ebb1e21a7c0b98154de1e40bffe0a05a2ad0f68`.
- El commit más reciente registra la decisión COMBAT-010-E: al comenzar una habilidad especial se descarta el ataque pendiente y se vacía la cola de ataques.
- El check `build-and-test` del commit auditado terminó con conclusión `success`.
- El workflow ejecuta Restore, Build Release, Test Release y benchmarks de rendimiento.

La CI satisfactoria confirma que el estado actual compila y supera la suite existente. No demuestra que COMBAT-010 esté implementado: las pruebas actuales no cubren esa política de entrada completa.

## 3. Mapa de ensamblados y dependencias

La solución mantiene las capas actuales:

| Ensamblado | Responsabilidad observada | Referencias de proyecto |
|---|---|---|
| `MythicalExodus.Domain` | Entidades, valores, invariantes, contratos, condiciones, cálculos y modelos de ejecución | Ninguna |
| `MythicalExodus.Application` | Casos de uso, coordinadores, scheduler, simulación y puertos | Domain |
| `MythicalExodus.Infrastructure` | Persistencia SQLite, catálogos y adaptadores concretos | Application y Domain |
| `MythicalExodus.Headless` | Composición del runtime y host sin gráficos | Application e Infrastructure |
| `MythicalExodus.Domain.Tests` | Pruebas unitarias, de integración, límites y persistencia | Domain, Application, Infrastructure y Headless |
| `MythicalExodus.Performance` | Benchmarks del núcleo y de operaciones integradas | Domain, Application e Infrastructure |

`Directory.Build.props` fija .NET 8, C# 12, nullable, implicit usings, warnings-as-errors y compilación determinista.

La dirección de dependencias está bien establecida. No hay motivo para reestructurar físicamente los ensamblados durante esta primera consolidación.

## 4. Inventario y matriz de reutilización

La clasificación siguiente distingue entre **mecanismo potencialmente general**, **mecanismo específico del juego** y **mecanismo mixto que requiere separar responsabilidades antes de extraerlo**.

| Componente | Ubicación actual | Responsabilidad comprobada | Clasificación y decisión |
|---|---|---|---|
| `ICalculationModule<TInput,TResult>` | Domain / Calculations | Contrato tipado para un cálculo determinista | Genérico candidato; conservar en uso dentro de Mythical Exodus |
| `ICalculationConsumerContract` | Domain / Calculations | Contrato versionado de salida | Genérico candidato |
| `ICalculationContractFactory<TResult,TContract>` | Domain / Calculations | Proyección tipada de resultado a contrato | Genérico candidato |
| `ICalculationConsumer<TContract>` | Domain / Calculations | Consumidor tipado | Genérico candidato |
| `CalculationCoordinator` | Application / Calculations | Registro productor-consumidor y distribución síncrona, ordenada y tipada | Genérico en intención y comportamiento; validar en el juego antes de extraer |
| `CombatImpactResolutionCoordinator` | Application / Calculations | Ordena el caso de uso de impacto, encadena cálculos y publica resultados | Específico de Mythical Exodus; no extraer |
| Calculadores ofensivo, defensivo, afinidad y resonancia | Domain/Application / Combat | Fórmulas y reglas aprobadas de combate | Específicos del juego; no generalizar ni alterar durante la extracción |
| `ActionDefinition<TContext>` | Domain / Actions | Identidad y precondiciones de una acción; no la ejecuta | Genérico candidato |
| `IGameCondition<TContext>` y `ConditionSet<TContext>` | Domain / Conditions | Evaluación pura, ordenada y acumulativa de condiciones | Genéricos candidatos |
| `ActionId` | Domain / Actions | Identificador estable | Genérico candidato; revisar convenciones antes de extraer |
| `CombatActionTimelineDefinition` y `CombatActionExecution` | Domain / Combat | Fases, ventanas discretas, cancelación y tiempo lógico | Mixto/específico: hoy depende del modelo de combate y puede adaptar contenido WeaponArt |
| `CombatEncounterActionScheduler` | Application / Combat | Reloj de encuentro, acciones activas, concurrencia, cola FIFO, cancelaciones y restauración | Específico en su forma actual; no extraer indiscriminadamente |
| `CombatActionInputRouter` | Application / Combat | Puente entre comandos ya normalizados y scheduler; interpreta Block | Específico y todavía incompleto respecto a COMBAT-010 |
| `HeadlessCombatRuntime` | Headless / Combat | Composition root que conecta reloj, scheduler, movimiento, persistencia, impactos y consumidores | Host específico del juego; no extraer |
| Sinks y contratos de impacto | Domain/Application/Headless | Estado de combatientes, elegibilidad de Muertebendita y observación de impactos | Mantener específicos; separar solo contratos demostrablemente agnósticos |

### 4.1. Hallazgos sobre coordinación de cálculos

`CalculationCoordinator` no calcula fórmulas ni posee estado de juego. Registra consumidores por identificador de productor y tipo exacto de contrato, distribuye en orden de registro y exige un predicado explícito para publicar desde `Execute`.

`CombatImpactResolutionCoordinator` es otra responsabilidad: coordina el caso de uso de impacto. Encadena ofensiva, afinidad, defensa, presión de Postura, resonancia y aplicación inmutable. No debe fusionarse con `CalculationCoordinator` ni convertirse en un coordinador universal de acciones.

La infraestructura de cálculo está integrada en Mythical Exodus y dispone de pruebas. La extracción genérica queda aplazada hasta que termine la validación de la arquitectura de acciones en el juego.

### 4.2. Hallazgos sobre acciones y condiciones

`ActionDefinition<TContext>` solo agrupa un identificador y condiciones. `ConditionSet<TContext>` evalúa todas las condiciones en orden y acumula fallos sin efectos secundarios. Son abstracciones pequeñas y útiles, pero no representan por sí solas el ciclo completo de una acción.

La línea temporal de combate sí contiene conceptos específicos: ventanas de contacto, fases de combate, ventanas de cancelación y perfiles de movimiento raíz. No debe trasladarse al framework tal como está sin separar previamente sus dependencias de combate y de contenido de armas.

## 5. Brecha funcional prioritaria: COMBAT-010

### 5.1. Estado actual observado

`CombatActionInputRouter.Submit` valida que el identificador de la solicitud coincida con el de la línea temporal y deriva la solicitud al scheduler. `SubmitBlockInput` añade interpretación del input Block y evita duplicar una acción Block activa o pendiente.

No hay en el router actual un selector completo que aplique la política COMBAT-010 para ataques, comandos no combativos y movimiento continuo.

El scheduler mantiene, por combatiente, una `Queue<PendingAction>` FIFO genérica. Puede aceptar solicitudes pendientes y procesarlas en orden cuando haya disponibilidad. Esta cola interna no equivale a la política de entrada del jugador.

### 5.2. Diferencias que deben resolverse

| Regla aprobada | Comportamiento actual comprobado | Trabajo requerido |
|---|---|---|
| Solo ataques fuertes/débiles usan una cola de entrada | El scheduler encola genéricamente acciones incompatibles | Añadir política de entrada del jugador antes de programar; no convertir la cola interna en cola de ataques |
| Máximo un ataque pendiente, separado del activo | La cola FIFO puede contener más de una solicitud | Implementar un único espacio de ataque pendiente y reemplazo latest-wins |
| Cancelar ataque activo vacía también el pendiente | El scheduler elimina la acción activa cancelada, pero no aplica por sí solo la regla de vaciar el pendiente de ataque | Coordinar cancelación y vaciado de la secuencia de ataques |
| Acciones no ofensivas no se cancelan/reemplazan una vez iniciadas | La cancelación genérica puede aplicarse a acciones activas que tengan ventana, salvo Dodge y Jump | La política de entrada debe impedir que un nuevo comando del jugador interrumpa acciones no ofensivas ya iniciadas |
| Habilidad especial vacía el ataque pendiente al comenzar | No hay regla específica de vaciado en `Schedule`; una solicitud puede quedar en la cola genérica | Vaciar el espacio de ataque pendiente al confirmar el inicio de la habilidad |
| Desplazamiento distinto de caminar descarta el ataque pendiente | El scheduler no identifica la secuencia de entrada de ataques ni la elimina por esa transición | Conectar el inicio efectivo del desplazamiento con la política de entrada |
| Ataque durante movimiento compatible requiere comando nuevo después de iniciado el movimiento | El scheduler evalúa perfiles de compatibilidad, pero no acredita por sí mismo el orden temporal de la nueva entrada respecto al inicio del movimiento | La capa de entrada debe validar ese orden antes de aceptar el ataque |
| Caminar es continuo e independiente | El scheduler tiene acciones temporales discretas como Run y Jump; no representa la política de caminar continuo | Mantener caminar fuera de la cola y del selector discreto |
| Resto de acciones no combativas conserva el último comando global | No existe selector global de último comando en el router | Implementar el comportamiento observable aprobado sin imponer canales técnicos prematuros |

### 5.3. Consecuencia arquitectónica

No se debe reemplazar la cola FIFO interna del scheduler sin estudiar todos sus consumidores: el scheduler también sirve para solicitudes de NPC/sistemas y para acciones aceptadas que esperan por compatibilidad temporal.

La solución debe separar tres responsabilidades:

1. **Política de entrada del jugador:** decide qué comando conserva el jugador, qué ataque queda pendiente y qué comando descarta o reemplaza a otro.
2. **Admisión/validación de acción:** comprueba estado contextual, condiciones, compatibilidad y reglas de cancelación.
3. **Scheduler de encuentro:** ejecuta acciones aceptadas en ticks deterministas, mantiene fases y resuelve concurrencia temporal.

La política de entrada no debe convertirse en propietaria de fórmulas, estado persistente de combatientes ni geometría.

## 6. Cobertura de pruebas existente y ausente

Pruebas inspeccionadas:

- `CombatActionInputRouterTests`: envío genérico, coincidencia de identificadores y escenarios de Block; no contiene casos COMBAT-010.
- `CombatEncounterActionSchedulerTests`: concurrencia, FIFO, cancelación por ventanas, compromiso enemigo y restauración de estado.
- `HeadlessCombatRuntimeTests`: restauración de acciones, impactos programados, bloqueo sostenido, intercambio de dos jugadores y retención diagnóstica.
- `CalculationCoordinatorTests` y `CombatImpactResolutionCoordinatorTests`: distribución de contratos e integración de cálculos de impacto.

La suite actual comprueba mecanismos importantes, pero no contiene todavía pruebas integradas para la política de comandos aprobada. Los casos nuevos deberán cubrir, como mínimo:

1. ataque activo + un único pendiente;
2. sustitución del pendiente por ataque más reciente;
3. cancelación del activo y vaciado del pendiente;
4. descarte del pendiente al iniciar defensa;
5. descarte del pendiente al iniciar desplazamiento distinto de caminar;
6. ataque fresco durante movimiento compatible, y rechazo de ataque introducido antes de iniciarlo;
7. habilidad especial que vacía el pendiente al comenzar;
8. acción no ofensiva activa que no puede ser interrumpida por otro comando;
9. selector global latest-wins para acciones no combativas;
10. caminar continuo, direcciones opuestas y separación respecto a colas discretas;
11. prioridad defensiva sobre un ataque pendiente cuando el ataque activo ya salió de su ventana de cancelación (COMBAT-010-F): el activo termina, el pendiente se descarta y la defensa se ejecuta después;
12. persistencia/restauración de la cola de ataque pendiente si se decide que forma parte del checkpoint autoritativo;
13. restricciones contextuales de escalada, pared, gancho, balanceo y estado aéreo.

Los casos 11 y 12 requieren revisar primero los contratos de persistencia y movimiento existentes; no se inventarán datos ni reglas espaciales para completar pruebas.

## 7. Reconciliación documental requerida

Se detectaron las siguientes inconsistencias:

1. `docs/combat-free-action-command-policy-v1.md` contiene en «Casos que permanecen pendientes de precisión» la interacción entre habilidad especial y ataque pendiente, aunque COMBAT-010-E ya la resolvió.
2. `docs/combat-design-decisions.md` repite esa cuestión como pendiente después de registrar COMBAT-010-E.
3. La política aprobada establece un único comando no combativo más reciente como resultado observable; la representación interna global o por canales es una decisión técnica, no una pregunta funcional abierta.
4. Los parámetros espaciales aún no definidos deben mantenerse como trabajo de diseño/movimiento, no como ambigüedad de la política de comandos.
5. `docs/architecture.md` y `docs/architecture-audit.md` conservan como referencia principal el commit `0633c3e`, anterior al HEAD auditado.

La especificación de comandos, incluidas las aclaraciones COMBAT-010-A a COMBAT-010-F, seguirá marcada como **aprobada y pendiente de integración** hasta que el comportamiento esté implementado y probado. Corregir la documentación no debe presentarse como implementación.

## 8. Orden de trabajo posterior a esta auditoría

### Incremento A — Reconciliar documentos
Corregir los pendientes obsoletos de COMBAT-010 y actualizar las referencias de baseline. No cambiar reglas aprobadas.

### Incremento B — Diseñar la política de entrada del jugador
Definir contratos y transiciones mínimos que cubran COMBAT-010, manteniendo separado el scheduler. Resolver explícitamente cómo se conecta el estado de movimiento al momento de recepción del comando.

### Incremento C — Implementar COMBAT-010 dentro de Mythical Exodus
Añadir la política a la ruta real de entrada y al runtime headless. Mantener las APIs de scheduler existentes para no romper usos internos válidos.

### Incremento D — Integración y regresión
Añadir pruebas unitarias, pruebas de integración del runtime, restauración de estado cuando corresponda, determinismo y benchmarks. Ejecutar CI antes de integrar.

### Incremento E — Evaluar extracción
Solo tras validar el sistema en Mythical Exodus, clasificar qué contratos/mecanismos pueden extraerse a Framework Multijuegos sin dependencias de combate. No se crea aún una nueva solución ni se cambia la dirección de dependencias.

## 9. Criterio de cierre de esta auditoría

La Fase 1 queda técnicamente caracterizada: se conoce qué componentes conservar, cuáles son candidatos genéricos, cuáles son específicos y cuál es la brecha inmediata para que Mythical Exodus aplique COMBAT-010.

La auditoría no modifica código de producción ni declara implementada la política de comandos. El siguiente cambio de código debe ocurrir después de reconciliar la documentación y especificar la frontera entre política de entrada y scheduler.
