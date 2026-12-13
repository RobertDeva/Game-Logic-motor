# Arquitectura de Mythical Exodus

**Estado de referencia:** actualización de la rama `phase-2/authoritative-spatial-movement`, commit `950a2127bb82ba884aa8be39c978e7cb6a565afd` (PR #47; pendiente de integración en `main`).

## Objetivo arquitectónico

El motor lógico se ejecuta sin depender de Unity, Unreal, Godot ni de una interfaz gráfica. Un motor gráfico futuro actuará como cliente/adaptador: traducirá entradas y presentará el estado autoritativo producido por el núcleo. El dominio no utiliza animaciones, GameObjects ni el reloj de pared como autoridad de las reglas.

## Capas y responsabilidades

### Domain — núcleo de reglas

Contiene entidades, objetos de valor, invariantes, cálculos y transiciones puras. No referencia otros proyectos de la solución ni bibliotecas de presentación o infraestructura. No conoce JSON, archivos, consola ni motores gráficos.

### Application — casos de uso y coordinación

Coordina operaciones del juego y define puertos/abstracciones que necesita. Depende de Domain. Aquí se componen flujos como registro de combatientes, resolución de impactos, pasos temporales, progresión y runtime headless. No implementa acceso concreto a archivos ni presentación.

### Infrastructure — adaptadores externos

Implementa carga/validación de contenido, persistencia y adaptadores técnicos. Puede depender de Application y Domain, nunca al revés. El almacén JSON compartido es persistencia durable de referencia y opera dentro de los límites de concurrencia documentados; no representa todavía almacenamiento de mundo a gran escala.

### Headless — host de composición

Compone los servicios y almacenes necesarios para ejecutar simulaciones sin gráficos. El runtime headless comparte un reloj lógico y estado temporal entre combatientes. También coordina el estado espacial autoritativo y la aplicación de movimiento raíz por tick, además de ofrecer rutas de procesamiento de impactos de bajo nivel y programados. No debe convertirse en propietario de reglas de dominio.

### Tests

Los proyectos de pruebas verifican reglas, invariantes, límites entre ensamblados, persistencia y flujos de integración. La CI .NET ejecuta restore, build y test.

## Dirección de dependencias

Las referencias entre proyectos son unidireccionales hacia Domain. Domain permanece aislado. Las pruebas automatizadas protegen las fronteras de ensamblados y determinadas rutas de escritura; el catálogo de propiedad y sus guards no interceptan universalmente todas las mutaciones posibles del proceso.

## Tiempo y simulación

Mythical Exodus utiliza una frecuencia lógica objetivo de 60 ticks por segundo. El reloj de simulación es explícito y determinista. Las reglas no consultan el reloj del sistema. El scheduler de encuentro y el runtime headless avanzan acciones sobre un reloj compartido; los intervalos y ventanas temporales se expresan en ticks enteros. La simulación espacial se actualiza secuencialmente en cada tick lógico y aplica el desplazamiento raíz del estado de acciones anterior antes de avanzar el scheduler, para no perder el último desplazamiento al completar una acción.

La integración temporal del combate conserva el orden impactos → fase temporal de recuperación/descarga. El checkpoint lógico avanza antes de resolver el lote de impactos. La atomicidad es por impacto individual, no por lote global; si una solicitud posterior falla, los impactos anteriores ya confirmados permanecen confirmados. La fase temporal puede reintentarse de forma independiente.

## Estado implementado comprobado

- Solución .NET 8/C# 12 con Domain, Application, Infrastructure, Headless y pruebas.
- Entidades, identidad/ciclo de vida del jugador, clases y atributos permanentes.
- 54 estadísticas derivadas tipadas, trazabilidad, grafo de dependencias y caché selectiva.
- Vitalidad segmentada, Postura, perfiles de combatientes y resolución central de impactos.
- Cálculo ofensivo/defensivo, afinidades, Resonancia del Impacto y Deuda.
- Reloj lógico, recuperación temporal y persistencia compartida JSON v8.
- Wallet de Almas, seis pools de energía y progresión transaccional.
- Contratos de acciones/condiciones y validación de solicitudes.
- Scheduler determinista de acciones por encuentro, concurrencia declarada, cola y cancelaciones sujetas a ventanas explícitas.
- Estado espacial decimal por combatiente, orientación planar normalizada y velocidad expresada como desplazamiento por tick.
- Perfiles acumulativos de movimiento raíz con interpolación decimal, transformados del espacio local al mundo y aplicados tick a tick por `CombatSpatialSimulation`.
- Validación de impactos programados contra la ventana activa de hitbox de la acción.
- Interpretador de entrada `Block` y resolver de respuesta defensiva como componentes de dominio independientes.
- Sistema Nemesis con progresión/persistencia según los límites descritos en su documentación.

## Estado incompleto del runtime de combate

La existencia del scheduler no equivale a un sistema físico completo. A la fecha de referencia:

- El cliente todavía debe convertir dispositivos físicos a comandos/fotogramas lógicos normalizados; no hay bindings de teclado/controlador.
- La simulación espacial aplica movimiento raíz de acciones con perfiles explícitos; todavía no existe locomoción libre ni contenido de movimiento definitivo para todas las técnicas.
- El estado espacial vive en el runtime headless y todavía no se persiste en el documento JSON de guardado.
- No hay hitboxes físicas, consultas barridas ni detección de colisiones que generen candidatos de impacto.
- `AdvanceAndProcessScheduled` valida el tiempo/propiedad/tipo de acción y la ventana activa, pero presupone que el llamador ya comprobó el contacto geométrico.
- Esquiva, salto, empuje de bloqueo en el aire y contraataques contextuales no están conectados como ciclo completo.
- No se ha demostrado aún un encuentro completo de principio a fin entre dos personajes con entrada, movimiento, contacto, defensa y consecuencias.

## Persistencia y límites

El documento compartido JSON v8 conserva los dominios actualmente incorporados (personajes, wallet, energías y estado temporal de combate) mediante una escritura compartida. No incluye todavía equipo, inventario, habilidades, efectos, compañeros, misiones, reputación ni el estado completo del mundo. La coordinación de persistencia/CAS está limitada a una instancia del proceso; no ofrece bloqueo entre procesos o instancias independientes.

La outbox de impactos ofrece entrega al menos una vez; los consumidores externos necesitan deduplicación durable. Los sinks headless son adaptadores de observación, no un Event Bus de producción.

## Documentos de estado

- [Auditoría arquitectónica](architecture-audit.md): matriz de capacidades y riesgos comprobados.
- [Auditoría documental 2026-12-13](repository-documentation-audit-2026-12-13.md): discrepancias y cambios documentales de esta revisión.
- [Integración temporal del combate](combat-temporal-runtime-integration.md): reloj, pasos, impactos, checkpoint y límites de atomicidad.
- [Scheduler de acciones por encuentro](combat-encounter-action-scheduler-v1.md): ejecución temporal, concurrencia y validación de impactos programados.
- [Movimiento espacial autoritativo v1.0](combat-spatial-movement-v1.md): estado espacial, orientación, perfiles root motion, integración tick a tick y límites de la fase.
- [Fundamento temporal de acciones](combat-action-timeline-foundation-v1.md): línea temporal de una acción.
- [Interpretación de Block](block-input-interpretation-v1.md): interpretación de entrada implementada como unidad independiente.
- [Runtime defensivo compartido](shared-defensive-combat-runtime-v1.md): especificación funcional común y estado parcial de implementación.
- [Decisiones funcionales de combate](combat-design-decisions.md): autoridad sobre reglas aprobadas y pendientes.

La arquitectura describe responsabilidades y capacidades comprobadas; las especificaciones funcionales no deben interpretarse como evidencia de implementación por sí solas.
