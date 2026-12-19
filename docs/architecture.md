# Arquitectura de Mythical Exodus

**Referencia auditada:** rama `main`, commit `0633c3e990209eefd3692a0ecfcebe92df2fedd0` (PR #79; 13 de diciembre de 2026, hora local). PR #78 ya está integrada en el baseline mediante el merge `7c8db946a9227c001a179a212f59422fb23feb69`.

**Nota de vigencia (19 de diciembre de 2026):** el texto de esta página conserva el snapshot arquitectónico anterior. La auditoría dirigida inicial y su actualización de estado están documentadas en [Auditoría técnica inicial para consolidar Mythical Exodus](mythical-exodus-first-architecture-audit-2026-12-15.md). COMBAT-010 ya tiene una implementación y pruebas en la rama acumulada de la PR #95 (`1e54bebb`), pero esa cadena sigue abierta y aún no está integrada en `main`; además, quedan verificaciones de movimiento contextual e integración descritas en la actualización de la auditoría.

## Objetivo arquitectónico

El motor lógico se ejecuta sin depender de Unity, Unreal, Godot ni de una interfaz gráfica. Un motor gráfico futuro actuará como cliente/adaptador: traducirá entradas normalizadas y presentará el estado autoritativo producido por el núcleo. El dominio no utiliza animaciones, GameObjects ni el reloj de pared como autoridad de las reglas.

## Capas y responsabilidades

### Domain — núcleo de reglas
Contiene entidades, objetos de valor, invariantes, cálculos y transiciones puras. No referencia otros proyectos de la solución ni bibliotecas de presentación o infraestructura. No conoce JSON, archivos, consola ni motores gráficos.

### Application — casos de uso y coordinación
Coordina operaciones del juego y define puertos/abstracciones. Depende de Domain. Aquí se componen flujos como registro de combatientes, resolución de impactos, pasos temporales, progresión, simulación espacial y runtime headless. No implementa acceso concreto a archivos ni presentación.

### Infrastructure — adaptadores externos
Implementa carga/validación de contenido y persistencia. El almacenamiento durable de partidas utiliza SQLite, con slots y transacciones; existe importación de partidas JSON heredadas. Los catálogos authored/static continúan usando JSON. La persistencia actual no equivale a un guardado integral del mundo.

### Headless — host de composición
Compone servicios y almacenes para ejecutar simulaciones sin gráficos. El runtime headless comparte reloj lógico y estado temporal entre combatientes; coordina scheduler, simulación espacial, geometría disponible, procesamiento de impactos y publicación/outbox. No debe convertirse en propietario de reglas de dominio.

### Tests
Las pruebas verifican reglas, invariantes, límites entre ensamblados, persistencia y flujos de integración. La CI ejecuta restore, build, test y benchmarks de rendimiento según el workflow del repositorio.

## Dirección de dependencias

Las referencias entre proyectos apuntan hacia Domain. Domain permanece aislado. Las pruebas protegen las fronteras de ensamblados y rutas específicas de escritura; el catálogo de propiedad y sus guards no interceptan universalmente todas las mutaciones posibles del proceso.

## Tiempo, acciones y simulación

Mythical Exodus utiliza una frecuencia lógica objetivo de 60 ticks por segundo. El reloj es explícito y determinista. El scheduler de encuentro coordina acciones, compatibilidad, colas y cancelaciones sujetas a ventanas declaradas.

La simulación espacial actual mantiene posición decimal, orientación planar y velocidad por tick. Los perfiles de movimiento raíz acumulan desplazamientos locales por keyframes y se aplican tick a tick en el runtime headless. Todavía no existe locomoción libre completa ni una política general de mezcla de múltiples perfiles de movimiento raíz concurrentes.

La integración temporal conserva el orden impactos → fase temporal de recuperación/descarga. El checkpoint lógico avanza antes de resolver el lote. La atomicidad es por impacto individual, no por lote global. La outbox ofrece entrega al menos una vez; los consumidores externos necesitan deduplicación durable.

## Estado implementado comprobado en main

- Solución .NET 8/C# 12 con Domain, Application, Infrastructure, Headless y pruebas.
- Identidad/ciclo de vida del jugador, clases, atributos y 54 estadísticas derivadas tipadas, con grafo de dependencias y caché selectiva.
- Vitalidad segmentada, Postura, perfiles de combatientes, cálculo ofensivo/defensivo, afinidades, Resonancia del Impacto y Deuda.
- Wallet de Almas, seis pools de energía y progresión transaccional.
- Contratos de acciones/condiciones, líneas temporales, scheduler determinista, concurrencia declarada, colas y cancelaciones por ventanas explícitas.
- Enrutamiento de comandos normalizados mediante `CombatActionInputRouter`; interpretación de `Block` por tick e integración de intent defensivo con el runtime de impacto programado.
- Estado espacial decimal autoritativo, orientación planar y perfiles acumulativos de movimiento raíz.
- Geometría arma-cuerpo y arma-arma, mapas de zonas corporales, detección de contactos, cinemática de contacto y muestreo adaptativo de barridos de arma.
- Catálogo de espada larga con 32 movimientos y asset `content/weapon-arts/longsword.motion.v1.json`, con 1,354 keyframes exactos a 60 Hz.
- Resolución determinista de choques entre armas con clasificación Strong/Middle/Weak, severidad por velocidad relativa y resultados limitados por el contrato de choque.
- Resolución central de impactos, outbox y publicación headless.
- Estado de jefes por fases, ejecución Muertebendita, derrota/resurrección y coordinadores Nemesis, con integración cruzada parcial validada.
- Persistencia SQLite de partidas con múltiples slots, transacciones, control de revisión e importación JSON heredada. El JSON authored/static permanece como formato de contenido.

## Evidencia de integración: qué está demostrado

- **PR #73:** el runtime headless integra dos tracks activos de armas y ejecuta la resolución de choque arma-arma.
- **PR #74:** un intercambio entre dos jugadores verifica un primer impacto con contacto geométrico arma-cuerpo, bloqueo mantenido, ausencia de daño a Vitalidad, presión de Postura, compromiso del bloqueo y contraataque encolado. El contraataque produce daño por la ruta de impacto programado; esta prueba no afirma que el segundo impacto haya ejecutado un segundo barrido geométrico.
- **PR #77:** cuatro escenarios de campaña integran transiciones de fases de jefe, cadena de ejecuciones/resistencia y retiro de Nemesis, derrota/resurrección/promoción del mismo registro Nemesis, y un lote ordenado de 32 impactos con outbox e idempotencia.
- La suite y los benchmarks de la PR #77 finalizaron correctamente antes de integrar el commit `44d100a9840695ea510a236f3830679d1bd5e35e`.

Estas pruebas no equivalen a un combate jugable completo ni a una simulación integral del mundo.

## Límites y trabajo pendiente

### Combate y movimiento
- Lectura de dispositivos físicos y bindings del cliente; el runtime recibe comandos/fotogramas normalizados.
- Locomoción libre, esquiva y salto espaciales completos.
- Política de mezcla de movimiento raíz cuando varias capas deban coexistir.
- Integración de todos los contactos geométricos con el pipeline de impactos, incluidas situaciones simultáneas y variedad de armas.
- Continuaciones tácticas persistentes de binds, desarmes, impulsos de actor y otras consecuencias no implementadas. El resolver de choque actual no debe atribuirse esos efectos.
- Contraataques contextuales automáticos y ciclo integral de interrupciones.
- Efectos de estado y sus reglas de aplicación/acumulación/resistencia.
- Repertorios completos de artes marciales y su conexión con progresión/habilidades.
- Combate prolongado de principio a fin entre dos o más combatientes.

### Persistencia y mundo
- El estado espacial runtime no forma parte todavía del guardado persistente.
- SQLite guarda los dominios integrados; no incluye aún todos los dominios de personaje ni el estado completo del mundo.
- La coordinación CAS/transaccional tiene límites de instancia documentados; no equivale a sincronización cloud o multiproceso.
- Event Bus de producción, reputación territorial, misiones, diálogo reactivo y simulación integral del mundo siguen pendientes.

### Ciclo de vida y memoria
- El sink headless mantiene un historial diagnóstico limitado a los 256 resultados más recientes. La deduplicación se conserva para impactos aún no confirmados y el ID se libera tras el ACK durable de la outbox. El dispatcher detiene la entrega ante el primer error, permitiendo reintentar la entrada pendiente antes de posteriores. Esta política limita la memoria diagnóstica sin convertir el sink en un Event Bus de producción.

## Persistencia: contrato actual

SQLite es el almacenamiento persistente de partidas y slots. Se mantienen compatibilidad e importación de JSON heredado. Los documentos JSON authored/static se utilizan para contenido, catálogos y tracks. No confundir persistencia de estado de partida con almacenamiento completo del mundo.

La outbox entrega al menos una vez. La idempotencia durable del commit de impacto corresponde al almacén temporal; los consumidores externos deben deduplicar. Los sinks headless son adaptadores de observación/prueba, no un Event Bus de producción.

## Documentos normativos y de estado

- [Auditoría arquitectónica](architecture-audit.md): matriz de capacidades y riesgos comprobados.
- [Matriz completa de validación](complete-mechanics-validation-matrix.md): cobertura unitaria, integración, estrés y escenarios pendientes.
- [Auditoría documental actual 2026-12-13](repository-documentation-audit-2026-12-13-current-main.md): reconciliación con main posterior a PR #77.
- [Persistencia SQLite](sqlite-game-save-storage-v1.md): slots, transacciones, CAS e importación JSON heredada.
- [Integración temporal del combate](combat-temporal-runtime-integration.md): reloj, pasos, impactos, checkpoint y atomicidad.
- [Scheduler de acciones por encuentro](combat-encounter-action-scheduler-v1.md): ejecución temporal, concurrencia y validación programada.
- [Movimiento espacial autoritativo](combat-spatial-movement-v1.md): estado espacial, orientación y root motion.
- [Reconstrucción histórica de espada larga](longsword-motion-source-reconstruction-v1.md): procedencia, reconstrucción y clasificación de 32 acciones.
- [Diseño de tracks de espada larga](longsword-animation-design-v1.md): contrato de poses y keyframes.
- [Reglas de choque entre armas](weapon-clash-resolution-rules-v1.md): clasificación, resultados y límites.
- [Decisiones funcionales de combate](combat-design-decisions.md): reglas aprobadas y pendientes.

La arquitectura describe capacidades comprobadas en el commit de referencia; las especificaciones funcionales no constituyen por sí solas evidencia de implementación.
