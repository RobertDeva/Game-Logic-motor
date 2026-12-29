# Mythical Exodus — Game Logic Motor

Motor lógico independiente para Mythical Exodus, un dungeon crawler / hack & slash centrado en combate de precisión, movilidad acrobática, progresión de riesgo y magia por fusión.

## Objetivo

Construir un núcleo de reglas de juego en C#/.NET 8 independiente de cualquier motor gráfico o interfaz. El mismo núcleo debe ejecutarse en pruebas automatizadas y desde un host headless; el renderer futuro consumirá estado publicado y no será autoridad de gameplay.

## Estado actual (29 de diciembre de 2026 — baseline funcional auditado 4e16141; auditoría y documentación integradas en main)

La cadena de admisión de input, scheduler neutral, coordinador compartido de acciones, checkpoints y SAVE-01 (#88, #89, #91, #92, #94 y #95) está integrada en main. La CI posterior al merge completó Restore, Build, Test y benchmarks correctamente.

El repositorio contiene modelos de personaje y ciclo de vida, clases y atributos, estadísticas derivadas y grafo de dependencias, recursos, wallet de Almas, progresión transaccional, cálculo ofensivo/defensivo, afinidades, Postura, Resonancia del Impacto, scheduler de acciones, política COMBAT-010, geometría de contacto y runtime headless.

### Combate y movimiento

El runtime tiene reloj lógico, acciones temporales, admisión de input del jugador, coordinación compartida de acciones y resolución central de impactos. La geometría actual cubre perfiles de arma, zonas corporales, contactos arma-cuerpo y arma-arma, manifolds y cinemática de contacto. El catálogo authored de espada larga contiene 32 movimientos y 1,354 keyframes a 60 Hz.

El movimiento espacial implementa root motion y desplazamiento direccional continuo con aritmética decimal determinista. Root motion tiene precedencia sobre el input continuo. La velocidad la proporciona el host.

Esto no equivale a locomoción completa ni a colisión general del personaje contra el mundo. Siguen pendientes el barrido de cuerpo contra obstáculos, respuesta/deslizamiento, estados de locomoción, navegación y simulación integral del mundo.

### Persistencia

SAVE-01 utiliza archivos JSON .sav por slot, snapshots atómicos, CAS por revisión y lease exclusivo de slot durante combate. El snapshot contiene cuatro dominios principales del jugador —personaje, wallet de Almas, energías y supervivencia Vitalidad/Postura— y una sección adicional de recibos idempotentes de recompensa.

Los encuentros interrumpidos no se restauran desde el .sav: acciones, scheduler, ticks, fases, enemigos, posición espacial, ledger y checkpoints operativos quedan fuera. Los constructores JSON/SQLite legacy permanecen disponibles para compatibilidad histórica; el runtime nuevo debe utilizar la composición modular con autoridad de seguridad del mundo.

## Trabajo abierto

- Barrido headless de cápsula de cuerpo contra caja/obstáculo, con primer contacto y normal fiable.
- Respuesta de movimiento separada y deslizamiento iterativo con pruebas de esquinas, aristas y vértices.
- Máquina de estados de locomoción y transiciones explícitas.
- Grafo de movimiento authored, validación offline y pathfinding.
- Pipeline general del mundo, snapshot/eventos públicos y persistencia espacial cuando exista un modelo de mundo.
- Integración progresiva de los repertorios marciales restantes y sus pruebas de runtime.

Consulta la [arquitectura](docs/architecture.md), la [auditoría arquitectónica](docs/architecture-audit.md), el [informe completo de auditoría](docs/repository-architecture-audit-2026-12-29.md), el [punto de continuidad](docs/architecture-continuity-collision-navigation-world-simulation-v1.md) y la [matriz de validación](docs/complete-mechanics-validation-matrix.md).

## Requisitos y comandos

- .NET 8 SDK
- Git

~~~bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build
~~~

## Estructura

- src/MythicalExodus.Domain: modelo de dominio y reglas puras.
- src/MythicalExodus.Application: casos de uso, políticas y coordinación.
- src/MythicalExodus.Infrastructure: catálogos, serialización y persistencia.
- src/MythicalExodus.Headless: composición y simulación lógica sin renderer.
- src/MythicalExodus.SaveSystem: contratos independientes de guardado y transacciones.
- tests/: pruebas automatizadas.
- benchmarks/: mediciones de rendimiento.
- docs/: arquitectura, decisiones y especificaciones funcionales.

## Principios

- El dominio no depende de consola, motor gráfico, archivos ni infraestructura.
- Las dependencias apuntan hacia el dominio.
- Los datos authored/static se mantienen fuera del código.
- Las reglas importantes se cubren con pruebas automatizadas.
- Se priorizan cohesión alta, acoplamiento bajo, contratos explícitos y cambios pequeños.
