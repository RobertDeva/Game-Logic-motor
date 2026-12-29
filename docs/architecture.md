# Arquitectura de Mythical Exodus

**Baseline de código auditado:** 4e161416d84636e27e7f31194401e14af8c8b4f6 (29 de diciembre de 2026); la auditoría y el punto de continuidad se integraron después en main.  
**Estado:** núcleo lógico .NET 8, independiente de motor gráfico. La auditoría vigente está en [Auditoría arquitectónica y de estado](repository-architecture-audit-2026-12-29.md).

## 1. Propósito y reglas

El motor lógico es la autoridad del juego. Los adaptadores de presentación consumen estado publicado; no deciden posiciones, impactos, progresión ni reglas. El núcleo debe poder ejecutarse en pruebas y en el host headless sin Unity, Unreal, Godot, consola ni reloj de pared.

Principios: dominio puro, dependencias hacia dentro, propiedad explícita de datos, contratos pequeños, tick lógico fijo, aritmética autoritativa determinista, pruebas headless y evolución incremental. Mythical Exodus es la implementación de referencia; la extracción a Framework Multijuegos sigue aplazada.

## 2. Proyectos y dependencias

| Proyecto | Responsabilidad |
|---|---|
| MythicalExodus.Domain | Entidades, valores, reglas puras, cálculos y contratos de dominio. No depende de infraestructura ni de motor gráfico. |
| MythicalExodus.Application | Casos de uso, políticas, coordinación, puertos y secuenciación. |
| MythicalExodus.Infrastructure | Repositorios, serialización, catálogos y adaptadores de persistencia. |
| MythicalExodus.Headless | Composición raíz y ejecución lógica sin renderer. |
| MythicalExodus.SaveSystem | Contratos independientes de slot, documento, secciones y transacciones. No depende de gameplay. |
| tests | Pruebas de dominio, aplicación, infraestructura, runtime y límites arquitectónicos. |
| benchmarks | Medición separada de geometría, simulación espacial y persistencia. |

## 3. Autoridad y propiedad

Cada dato autoritativo tiene un propietario. Los consumidores solicitan transiciones mediante servicios o coordinadores; no escriben directamente sobre repositorios ajenos. Las proyecciones derivadas se recalculan o publican según sus dependencias, y los snapshots de persistencia se confirman como una unidad.

El host headless compone los servicios y proporciona las autoridades externas que el dominio no puede inferir, como la seguridad real de un punto de descanso.

## 4. Acciones y combate

ActionExecutionRuntime posee el reloj de acciones, ejecuciones activas e identidad de eventos de timeline. ActionExecutionCoordinator conecta solicitudes con ese runtime sin convertirse en scheduler de combate. La política de admisión pertenece al subsistema que la define.

CombatEncounterActionScheduler gobierna el encuentro. PlayerCombatActionAdmissionPolicy implementa COMBAT-010: ataques fuertes/débiles con una única intención pendiente y sustitución definida; el resto de comandos conserva el último comando admisible, con precedencias y cancelaciones aprobadas. Las acciones ya comprometidas respetan sus ventanas y reglas de no cancelación.

La implementación está integrada en main mediante la cadena #88, #89, #91, #92, #94 y #95. Esto no significa que exista ya un bus universal de comandos para IA y mundo.

## 5. Orden de ejecución actual

El runtime de combate tiene un orden explícito y probado: registrar la intención de tick, avanzar el reloj lógico, actualizar movimiento espacial con las acciones activas, avanzar el scheduler, procesar las políticas de admisión pendientes, resolver solicitudes de impacto y ejecutar la fase temporal y entrega de eventos/checkpoints correspondiente.

Este orden pertenece al runtime de combate actual. La futura tubería general del mundo deberá mapearlo y preservar sus precedencias antes de definir un nuevo orden contractual.

## 6. Geometría y movimiento actuales

La geometría de combate usa esferas y cápsulas para perfiles de armas y zonas corporales. Incluye intersecciones, broad/narrow phase, manifolds, cinemática de contacto, muestreo adaptativo de barridos arma-cuerpo y contactos arma-arma. La resolución de daño y Postura permanece separada y pasa por el coordinador central de impactos.

El movimiento espacial mantiene posición y orientación autoritativas, root motion y desplazamiento direccional continuo. La entrada continua es transitoria, relativa al facing y normalizada con decimal; root motion tiene precedencia. La velocidad la proporciona el host.

**Límite:** esto no implementa colisión de cuerpo contra obstáculos, respuesta de deslizamiento, gravedad, salto espacial completo, locomoción contextual ni navegación. El barrido de armas por subpasos no es un sustituto de un barrido analítico de cápsula contra obstáculo.

## 7. Persistencia

La ruta modular SAVE-01 usa snapshots JSON .sav por slot, commits atómicos, compare-and-swap por revisión y lease exclusivo durante combate. Requiere cuatro dominios principales del jugador —personaje, wallet de Almas, energías y supervivencia Vitalidad/Postura— y puede incluir una sección adicional de recibos de recompensa idempotentes.

El encuentro, acciones, scheduler, ticks, enemigos, posición espacial, ledger y checkpoints interrumpidos no forman parte del .sav. El combate se mantiene en memoria; tras una interrupción se recupera el último snapshot seguro confirmado.

Los constructores JSON/SQLite legacy permanecen disponibles para compatibilidad histórica y pueden conservar checkpoints operativos. El host nuevo debe usar la composición modular con autoridad de seguridad del mundo; no debe seleccionar accidentalmente los constructores legacy.

## 8. Sistemas todavía no construidos

No hay todavía grafo de movimiento authored, A*, NavMesh, máquina de estados de locomoción, evitación entre agentes, colisión de cuerpos contra obstáculos, pipeline general del mundo, Event Bus de producción, snapshot global para renderer ni persistencia integral del mundo.

## 9. Punto de continuidad

La siguiente etapa se guía por [Punto de continuidad: colisiones, navegación y simulación del mundo](architecture-continuity-collision-navigation-world-simulation-v1.md). El primer incremento es el inventario de geometría/movimiento/tick; el siguiente será un barrido headless de cuerpo contra obstáculo con detección y respuesta separadas.