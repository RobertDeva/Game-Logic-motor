# Auditoría arquitectónica y de estado — Mythical Exodus

**Fecha:** 29 de diciembre de 2026  
**Baseline funcional auditado:** 4e161416d84636e27e7f31194401e14af8c8b4f6; la actualización documental posterior también está integrada en main  
**CI posterior a la integración:** ejecución 52575153624, Restore, Build, Test y benchmarks completados correctamente.  
**Alcance:** exclusivamente Mythical Exodus / Game-Logic-motor. Framework Multijuegos queda fuera.

## 1. Dictamen ejecutivo

El repositorio ya contiene un núcleo lógico significativo y una base de combate headless con límites de dominio, coordinación de acciones, cálculo central de impactos, geometría de contacto de armas y persistencia modular del jugador. La cadena de integración de admisión, scheduler, ejecución compartida, checkpoints y SAVE-01 está incorporada en main.

La nueva dirección de arquitectura es compatible con lo existente si se mantiene incremental. El repositorio no contiene todavía un sistema general de colisión de cuerpos contra obstáculos, respuesta de movimiento/deslizamiento, máquina de estados de locomoción, grafo de navegación ni simulación integral del mundo. La geometría de combate existente no debe presentarse como si ya resolviera esos problemas.

La recomendación es mantener el combate como sistema de referencia y comenzar por el Incremento 0 definido en el documento de continuidad: inventario de geometría, movimiento y orden real del tick. Ese inventario está realizado en esta auditoría. El siguiente desarrollo técnico debe ser un barrido headless de una forma de cuerpo contra un obstáculo sencillo, con detección y respuesta separadas.

## 2. Baseline e inventario del repositorio

El árbol auditado contiene:

- 405 archivos versionados.
- 5 proyectos de producción: Domain, Application, Infrastructure, Headless y SaveSystem.
- 188 archivos C# bajo src/.
- 102 archivos C# de pruebas.
- 94 documentos bajo docs/.
- Un proyecto de benchmarks independiente.

La solución continúa siendo .NET 8 y no incorpora dependencias de Unity, Unreal, Godot ni de un renderer.

### Dirección de dependencias

~~~text
MythicalExodus.Domain
        ↑
MythicalExodus.Application
        ↑
MythicalExodus.Infrastructure
        ↑
MythicalExodus.Headless

MythicalExodus.SaveSystem — contratos independientes, sin referencias a gameplay
Tests y benchmarks — consumidores de los proyectos que validan
~~~

Las pruebas de límites arquitectónicos y propiedad de datos verifican parte de estas fronteras. Esto no significa que todos los futuros subsistemas ya tengan contratos definidos.

## 3. Integración de ramas

La cadena siguiente quedó integrada en main:

- PR #88 — admisión de input del jugador.
- PR #89 — separación neutral entre admisión y ejecución.
- PR #91 — coordinador compartido de ejecución de acciones.
- PR #92 — contrato de checkpoints y entrega de eventos de acciones.
- PR #94 — contrato del ciclo de vida SAVE-01 en el host.
- PR #95 — sistema independiente de guardado y runtime modular.

La reconciliación de historia conservó los cambios recientes de main en el importador legacy y las versiones más completas del importador y sus pruebas en la rama SAVE-01. El árbol final fue validado por CI después de la integración.

En la revisión de las 99 ramas existentes, la mayor parte del trabajo no incluido en esta cadena era histórico, ya estaba representado en main o duplicaba contratos actuales. La rama audit/combat-coherence-and-perfect-block propone un PerfectBlockCoordinator independiente, pero el coordinador central de impactos ya calcula y aplica la Resonancia del Impacto y sus efectos; incorporar otro propietario para esa transición duplicaría autoridad. No se integró.

La PR #85 sigue abierta como implementación anterior de límites seguros. Su principio de no confirmar escrituras durante el combate ya está representado y ampliado por el ciclo de vida legacy y la ruta modular SAVE-01; sus cambios están supersedidos por el código más completo de main y no deben fusionarse encima. La PR #86 incorpora esta actualización documental y el punto de continuidad arquitectónica.

## 4. Capacidades implementadas

### 4.1 Dominio, atributos y estadísticas

Existen modelos de personaje, clases, atributos, estadísticas derivadas, modificadores, grafo de dependencias y caché de proyecciones. La autoridad de los datos y las rutas de actualización están protegidas mediante servicios, contratos y pruebas de arquitectura.

### 4.2 Acciones y combate

El runtime compartido de acciones es independiente del scheduler de combate. ActionExecutionCoordinator conecta solicitudes con el runtime; las políticas de admisión siguen siendo propiedad del subsistema que las define. CombatEncounterActionScheduler conserva las reglas temporales del encuentro y PlayerCombatActionAdmissionPolicy implementa COMBAT-010.

Esto es una base reutilizable, pero todavía no constituye un sistema universal de comandos para jugador, IA, navegación y mundo. La integración actual consumidora principal es el combate.

El cálculo ofensivo, defensivo, afinidades, presión y recuperación de Postura, Resonancia del Impacto, ledger, outbox y coordinación de consecuencias están separados en componentes verificables. La lógica de bloqueo perfecto ya forma parte de la resolución central; no se necesita un segundo coordinador independiente. La evidencia de integración incluye el clash de armas (#73), el intercambio headless entre dos combatientes (#74) y la campaña de mecánicas integradas (#77); son escenarios acotados, no una demo jugable ni un loop completo de juego.

### 4.3 Geometría y movimiento existentes

El código de geometría de combate utiliza esferas y cápsulas. Tiene intersecciones, perfiles de arma, zonas corporales, broad phase, narrow phase, manifolds de contacto, cinemática relativa, rearmado de contactos y detección arma-arma.

Los barridos de arma-cuerpo emplean subpasos deterministas adaptativos entre muestras. El detector devuelve el primer subpaso muestreado que intersecta; no es un cálculo analítico general del primer instante de contacto. La rotación intermedia no se reconstruye entre los extremos de la muestra.

CombatGeometryQuery.SweptSphereIntersects representa el volumen barrido de una esfera lineal como una cápsula y devuelve una respuesta booleana. No entrega por sí sola tiempo de primer contacto ni normal.

CombatContactManifoldCalculator calcula punto, normal y penetración para las formas actuales. Si los puntos centrales coinciden, la normal puede ser nula. Una futura respuesta de movimiento necesita definir de forma explícita los casos degenerados.

CombatSpatialSimulation mantiene estado espacial decimal, orientación, root motion y movimiento direccional continuo. La dirección local se normaliza determinísticamente y root motion tiene precedencia sobre el input continuo. La velocidad por tick la suministra el host; todavía no existe una fórmula de locomoción basada en atributos, carga, terreno o estados.

### 4.4 Persistencia SAVE-01

La integración modular usa archivos .sav JSON por slot, snapshots completos, revisión/CAS, escritura atómica y lease exclusivo de slot durante combate. El snapshot requiere cuatro dominios principales: personajes, wallet de Almas, energías y supervivencia Vitalidad/Postura. Las nuevas escrituras incluyen además una sección de recibos de recompensas idempotentes; el loader admite esa sección como opcional para compatibilidad.

La ruta modular no persiste acciones, scheduler, ticks, fases, posición de enemigos, ledger de impactos ni checkpoints de un encuentro interrumpido. El combate se mantiene en memoria; tras una interrupción se recupera el último snapshot seguro confirmado.

Los constructores JSON/SQLite legacy permanecen disponibles para compatibilidad y pueden conservar checkpoints operativos históricos. El host del juego nuevo debe utilizar la composición modular —preferentemente CreateModularWithWorldSafety— y no los constructores legacy si debe garantizarse la regla de no reanudar combates interrumpidos.

## 5. Brechas frente a la nueva arquitectura

| Área | Estado comprobado | Brecha real |
|---|---|---|
| Contacto arma-cuerpo y arma-arma | Implementado | Es geometría de combate, no colisión general de locomoción. |
| Barrido de cuerpo contra obstáculo | No implementado | Falta una consulta de primer contacto cuerpo-obstáculo, comenzando por cápsula contra caja. |
| Respuesta de colisión | No implementada como sistema de locomoción | Falta desplazamiento restante, proyección y resolución iterativa de contactos. |
| Formas geométricas | Esferas y cápsulas | No hay caja/OBB general ni expansión Minkowski para el nuevo contrato. |
| Locomoción | Root motion y desplazamiento direccional continuo | Faltan estados suelo/aire/pared/escalada/gancho/balanceo y transiciones explícitas. |
| Navegación | No implementada | No hay grafo de movimiento authored, A*, validación offline ni evitación local de agentes. |
| Simulación del mundo | Runtime headless centrado en combate | No hay pipeline general del mundo, reloj de mundo, Event Bus de producción ni persistencia espacial. |
| Presentación | Snapshots espaciales y outboxes específicos | Falta un snapshot público de mundo y un contrato general de eventos para renderer; no existe renderer nulo separado. |
| Rendimiento SAVE-01 | Benchmarks existentes para geometría, espacio y persistencia SQLite legacy | No hay benchmark dedicado de commits, leases y carga de archivos .sav. |
| Determinismo | Tick fijo, decimal y orden explícito en rutas existentes | Falta un contrato global de replay, semillas, orden de comandos de todos los subsistemas y reglas de escritura paralela. |

## 6. Orden real del runtime actual

El orden implementado en HeadlessCombatRuntime no debe confundirse con la tubería futura del mundo. En el camino de avance se registra la intención de tick y se avanza el reloj lógico; por tick se actualiza el movimiento espacial con las acciones activas, se avanza el scheduler, se procesan las políticas de acciones pendientes (compatibilidad legacy y admisión del jugador), y después se resuelven impactos y el paso temporal correspondiente. El runtime mantiene además los límites de checkpoint y entrega de outbox.

La nueva tubería propuesta —recepción/normalización, admisión, aplicación en límite de tick, acciones, movimiento/colisiones, consecuencias y publicación— debe reconciliarse contra este orden real antes de convertirse en contrato. No debe imponerse como una reescritura que altere precedencias ya validadas.

## 7. Riesgos y deuda documental

1. Los constructores legacy siguen permitiendo restaurar checkpoints operativos. La composición modular debe ser la única ruta usada por el juego nuevo.
2. Los documentos históricos todavía citan PR #96 y describen la integración SAVE-01 como no fusionada; esas referencias deben quedar identificadas como snapshots históricos o actualizarse.
3. El README y las páginas de arquitectura se han reconciliado en esta actualización; los documentos fechados anteriores permanecen como snapshots históricos.
4. La documentación de movimiento contiene un bloque de locomoción continua con saltos de línea escapados que debe normalizarse.
5. Algunos documentos describen el barrido de armas como contacto entre muestras; no deben extrapolarlo a un barrido analítico general de obstáculos.
6. El workflow de CI quedó configurado para todos los branches. Tras cerrar la cadena apilada conviene reducir los triggers a main y PRs cuyo destino sea main, evitando ejecuciones accidentales sobre ramas históricas.

## 8. Curso de acción recomendado

### Paso 1 — Cerrar el inventario (completado)

Conservar este documento y el punto de continuidad como referencia de lo que existe y lo que no existe. No crear otro motor de movimiento ni otra autoridad de combate.

### Paso 2 — Barrido mínimo de locomoción

Definir un resultado geométrico pequeño con tiempo normalizado del primer contacto, normal fiable, referencia estable del obstáculo y punto opcional de diagnóstico. Implementar primero cápsula de cuerpo contra caja sencilla, con aritmética determinista y pruebas headless de cara, tangencia, esquina, arista, vértice, solapamiento inicial y más de un contacto en un tick.

### Paso 3 — Respuesta separada

Implementar la política de desplazamiento restante y proyección sobre el plano de contacto en un componente distinto del detector. Añadir límites deterministas de iteración y pruebas de esquinas y corredores.

### Paso 4 — Locomoción

Definir estados y transiciones explícitas. Integrar el movimiento continuo existente sin alterar root motion ni COMBAT-010; decidir sus compatibilidades mediante pruebas.

### Paso 5 — Grafo de movimiento

Diseñar el formato authored, nodos, aristas, costes y validación offline. Introducir A* solo después de que el grafo y sus restricciones estén definidos.

### Paso 6 — Pipeline y presentación

Reconciliar el orden actual del tick con comandos, colisiones, consecuencias, eventos y snapshots. Crear el consumidor nulo únicamente si demuestra una frontera que el host headless actual no cubre.

### Paso 7 — Mundo y evitación

Añadir evitación entre agentes y simulación del mundo después de validar por separado geometría, respuesta, locomoción y navegación.

## 9. Conclusión

La arquitectura nueva debe adoptarse como dirección de evolución, no como motivo para reemplazar el combate que ya funciona. El próximo incremento no es NavMesh, A*, IA de navegación ni una simulación integral del mundo: es una consulta de barrido de cuerpo contra obstáculo, pequeña, aislada y verificable.