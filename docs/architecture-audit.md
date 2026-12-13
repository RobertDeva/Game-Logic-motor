# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** `RobertDeva/Game-Logic-motor`  
**Rama revisada:** `main`  
**Commit de referencia:** `f9fc7e6399e5b1d3bfc540669c0fe9746d15def5` (`main`; PR #47 integrada)  
**Fecha de revisión:** 13 de diciembre de 2026  
**Alcance:** revisión dirigida de arquitectura, documentación, runtime headless, línea temporal de acciones, scheduler de encuentro, validación de impactos programados, entrada Block, simulación espacial y CI. Esta auditoría no afirma haber inspeccionado exhaustivamente cada línea de todos los archivos.

## 1. Dictamen ejecutivo

El repositorio contiene un núcleo lógico funcional con varios subsistemas ya implementados e integrados. La arquitectura por capas se conserva. Desde la auditoría anterior se completó una parte importante de la infraestructura temporal de combate: el modelo de línea temporal se conecta a un scheduler de encuentro, el runtime headless coordina dos instancias reales de `PlayerCharacter` en un reloj común y una ruta de impacto programado valida que la acción del atacante esté en su ventana activa de hitbox.

La Fase 1 de integración lógica de entradas quedó completada: `CombatActionInputRouter` conecta solicitudes normalizadas al scheduler; `Block` se interpreta, programa y transporta hasta el impacto; el runtime consulta la fase real de la acción defensiva y entrega la respuesta al coordinador central. La CI de las dos PR de esta fase y la CI posterior de `main` finalizaron correctamente. La implementación todavía no constituye un combate jugable completo: la validación del impacto sigue siendo temporal y de propiedad/tipo, no geométrica. La base espacial y el movimiento raíz determinista quedaron integrados en `main` mediante PR #47. Hitboxes físicas, colisiones y generación de candidatos por contacto real siguen pendientes.

La CI de PR #47 completó Restore, Build y Test correctamente: 472/472 pruebas aprobadas en el commit `950a2127bb82ba884aa8be39c978e7cb6a565afd`.

## 2. Matriz de capacidades

| Área | Estado comprobado |
|---|---|
| .NET 8 / C# 12, solución y CI | Implementados; CI de commit de referencia aprobada |
| Domain / Application / Infrastructure / Headless | Implementados; límites de dependencias cubiertos por pruebas |
| Identidad, clases y atributos permanentes | Implementados |
| Estadísticas derivadas | 54 salidas tipadas, contribuciones trazables y calculador central |
| Grafo de dependencias y caché selectiva | Implementados |
| Vitalidad segmentada y Postura | Implementadas |
| Cálculo ofensivo/defensivo y afinidades | Implementados |
| Resonancia del Impacto y Deuda | Integradas en resolución central de impactos |
| Resolución central de impactos | Implementada para las rutas existentes, con consumidores y outbox |
| Reloj lógico y fase temporal | Implementados en runtime headless |
| Persistencia compartida | JSON v8; no equivale a guardado completo del mundo |
| Wallet de Almas y seis pools de energía | Modelo, servicios y persistencia implementados |
| Progresión transaccional | Commit conjunto de personaje, wallet y combate; energía incluida cuando existe su snapshot |
| Modificadores de atributos | Modelo declarativo; evaluación/stacking pendiente |
| Contratos de acciones y condiciones | Implementados |
| Línea temporal de acción | Implementada en Domain |
| Scheduler por encuentro | Implementado e integrado en Headless |
| Concurrencia, colas y cancelación temporal | Implementadas según perfiles y ventanas explícitas del scheduler |
| Dos PlayerCharacter en reloj común | Prueba de integración implementada |
| Impactos programados | Validación de propiedad, rol/tipo, acción activa y ventana de hitbox implementada |
| Interpretación de entrada Block | Conectada al scheduler y a la resolución de impacto en Headless; intent por fotograma |
| Enrutamiento de comandos de ataque/acción | `CombatActionInputRouter` conectado al scheduler; las definiciones y precondiciones siguen siendo responsabilidad del caller |
| Integración de Block con scheduler y resolución de impacto | Implementada en runtime headless; consulta la fase activa y preserva COMBAT-002 |
| Estado espacial decimal autoritativo y orientación planar | Implementados e integrados en `main` mediante PR #47; estado runtime headless |
| Movimiento raíz por perfiles acumulativos y simulación por tick | Implementados e integrados en `main` mediante PR #47; sin contenido de movimiento final balanceado |
| Movimiento raíz simultáneo por combatiente | No se permite sin política de mezcla; la segunda acción queda en cola |
| Hitboxes físicas, consultas barridas y colisiones | Pendientes |
| Generación geométrica de candidatos de impacto | Pendiente |
| Esquiva/salto físicos y empuje COMBAT-006 | Pendientes |
| Contraataques contextuales automáticos | Pendientes de integración |
| Encuentro completo de combate entre dos personajes | No demostrado |
| Event Bus de producción | Pendiente; sinks headless no lo sustituyen |
| Guardado integral de personaje/mundo | Pendiente |
| Coordinación multiproceso/multiinstancia | Pendiente |

## 3. Scheduler y ciclo temporal de acciones

El dominio contiene `CombatActionTimelineDefinition` y `CombatActionExecution`, con fases `Startup`, `Active`, `Recovery`, `Completed` y `Cancelled`. Las ventanas activas y de cancelación se expresan en ticks discretos. No se inventan ventanas de cancelación cuando el contenido no las declara.

`CombatEncounterActionScheduler` coordina las ejecuciones por combatiente y encuentro. Permite concurrencia solo cuando los perfiles declaran compatibilidad, conserva colas FIFO para solicitudes incompatibles que pueden esperar, rechaza combinaciones expresamente prohibidas y aplica cancelaciones únicamente en ventanas válidas de Startup/Active. Dodge y Jump conservan su compromiso no cancelable según las reglas implementadas en el scheduler.

`HeadlessCombatRuntime` integra el scheduler en el reloj lógico común. Las pruebas cubren dos instancias reales de `PlayerCharacter`, independencia de ejecuciones, ciclo de vida del combatiente, concurrencia seleccionada, cola y cancelación temporal.

## 4. Validación de impactos programados: límite exacto

La ruta `AdvanceAndProcessScheduled` recibe `ScheduledCombatImpactRequest`, que vincula un candidato de impacto con una instancia de acción. Antes de procesar, comprueba:

1. que el atacante esté registrado y su rol coincida;
2. que la instancia de acción pertenezca al atacante y siga activa;
3. que el tipo de acción sea compatible con la categoría del impacto y el rol;
4. que la ventana activa de hitbox esté abierta en el tick de resolución.

Esta ruta impide resolver impactos fuera de las ventanas temporales declaradas. **No calcula intersecciones, no consulta posiciones, no crea hitboxes físicas y no demuestra contacto.** El llamador debe aportar un candidato únicamente después de validar contacto real. `AdvanceAndProcess` permanece como ruta de bajo nivel para escenarios donde el contacto ya fue validado; el flujo de gameplay debe preferir la ruta programada.

## 5. Entrada Block y runtime defensivo

`CombatBlockInputInterpreter` separa flanco de pulsación y estado mantenido, y registra si la activación ocurrió dentro de una ventana perfecta expresada en ticks. `CombatDefenseResponseResolver` decide entre bloqueo normal, perfecto o ausencia de respuesta efectiva usando el estado lógico de la acción en el impacto, la elegibilidad del ataque y el equipo.

`CombatActionInputRouter` interpreta fotogramas de Block, programa una única acción activa/pendiente por combatiente y conserva el intent del fotograma. `ScheduledCombatImpactRequest` puede transportar ese intent hasta el impacto. Tras avanzar el scheduler al tick de resolución, `HeadlessCombatRuntime` consulta si el defensor tiene una acción Block en fase `Active`, evalúa el intent con `CombatDefenseResponseResolver` y crea una solicitud inmutable con la respuesta seleccionada. `CombatImpactResolutionCoordinator` sigue siendo el único punto que aplica las consecuencias de bloqueo y COMBAT-002.

La integración no lee dispositivos físicos ni define bindings; el cliente debe entregar fotogramas normalizados. Tampoco detecta contacto geométrico: el candidato debe llegar validado desde la futura capa espacial.

## 6. Persistencia y consistencia

El almacén compartido activo utiliza esquema JSON v8. Conserva los dominios actualmente integrados: personajes, wallet de Almas, estado runtime de energías y estado temporal de combate. No es un guardado completo del mundo ni de todos los dominios de personaje.

La transacción de progresión confirma personaje, wallet y estado de combate; cuando existe `PlayerEnergyState`, también incluye su snapshot y revisión. La coordinación de revisiones y escritura está limitada a una instancia del proceso. No ofrece bloqueo distribuido ni coordinación entre procesos independientes.

La atomicidad de impactos es por impacto individual, no por lote completo. Si una solicitud posterior falla, los impactos anteriores confirmados permanecen aplicados. El checkpoint del reloj avanza antes de resolver el lote. La fase temporal de recuperación/descarga se procesa después del lote y puede reintentarse separadamente. La outbox ofrece entrega al menos una vez; los consumidores externos necesitan deduplicación durable por ImpactId.

## 7. Propiedad y estadísticas

El catálogo de propiedad declara los propietarios de los dominios que ya existen. El guard runtime verifica determinadas rutas concretas de escritura y las pruebas protegen las rutas cubiertas. No es una interceptación universal de toda mutación.

El calculador central mantiene 54 salidas derivadas tipadas. El grafo de dependencias y la caché por entidad permiten invalidación selectiva. Los modificadores continúan como datos declarativos; no debe introducirse un evaluador hasta que estén aprobadas las reglas de stacking, exclusiones, overrides, límites y redondeo.

## 8. Riesgos y límites que deben permanecer visibles

- No asumir rollback global del lote de impactos.
- No reejecutar impactos ya confirmados al reintentar la fase temporal.
- No usar la ruta de bajo nivel para gameplay si el contacto no ha sido validado previamente.
- No confundir una ventana de hitbox temporal con una hitbox geométrica.
- No introducir ventanas de cancelación, geometría, i-frames ni reglas de respuesta no aprobadas.
- No presentar el JSON v8 como guardado integral del mundo.
- No presentar sinks headless como Event Bus de producción.

## 9. Secuencia recomendada de trabajo

**Fase 1 — Enrutamiento lógico de entradas: completada e integrada.** El router conecta comandos normalizados, el scheduler admite compatibilidades simétricas y Block llega al impacto mediante un intent asociado a la solicitud programada. Las pruebas headless cubren enrutamiento, bloqueo normal, liberación antes del impacto y activación perfecta.

**Fase 2 — Fundación espacial autoritativa: implementada e integrada en `main` mediante PR #47; CI aprobada con 472/472 pruebas.** Incluye estado espacial decimal, orientación planar, perfiles de movimiento raíz acumulativo, avance determinista por tick e integración con reloj/scheduler headless.

**Siguiente secuencia:**

1. Implementar consultas geométricas barridas, colisiones y generación de candidatos de impacto por contacto real.
2. Conectar esquiva, salto, bloqueo en salto y empuje COMBAT-006 a la geometría real.
3. Definir y aprobar contenido de movimiento raíz para locomoción y técnicas, además de una futura política de mezcla cuando varias capas de movimiento deban coexistir.
4. Validar escenarios de dos PlayerCharacter de principio a fin: entrada, acción, movimiento, contacto, defensa, Vitalidad, Postura y continuidad.
5. Mantener IA y networking fuera de esta fase.

Cada incremento debe preservar las decisiones aprobadas, añadir pruebas headless y pasar CI antes de integrarse.
