# Mythical Exodus — Game Logic Motor

Motor lógico independiente para **Mythical Exodus**, un dungeon crawler / hack & slash centrado en combate de precisión, movilidad acrobática, progresión de riesgo y magia por fusión.

## Objetivo

Construir en C# un núcleo de reglas de juego independiente de cualquier motor gráfico o interfaz. El mismo núcleo deberá poder ejecutarse en pruebas automatizadas y desde un host headless, y posteriormente integrarse con un motor gráfico sin incorporar dependencias de este.

## Estado

El núcleo incluye identidad y ciclo de vida de entidades, atributos del jugador, 54 estadísticas derivadas tipadas, recursos segmentados, perfiles autoritativos de combatientes, contextos de impacto, resolución centralizada de impactos, recuperación temporal, persistencia del estado de combate y host headless. El jugador se registra desde PlayerCharacter; enemigos y jefes se registran mediante perfiles de contenido con sus propios máximos y barras de Vitalidad. El scheduler de acciones, la máquina de estados/cancelaciones, la simulación espacial y el guardado completo del mundo/personajes siguen pendientes.

## Requisitos

- .NET 8 SDK
- Git

## Estructura

- src/MythicalExodus.Domain: modelo de dominio y reglas puras.
- src/MythicalExodus.Application: casos de uso, definiciones y coordinación del juego.
- src/MythicalExodus.Infrastructure: adaptadores de persistencia.
- src/MythicalExodus.Headless: composición y ejecución sin motor gráfico.
- tests/: pruebas automatizadas.
- docs/: arquitectura, decisiones y especificación funcional.

## Compilar y probar

~~~~bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build
~~~~

## Principios

- El dominio no depende de consola, motor gráfico, archivos ni infraestructura.
- Las dependencias apuntan hacia el dominio.
- Los datos de contenido se mantienen fuera del código.
- Las reglas importantes se cubren con pruebas automatizadas.
- Se priorizan cohesión alta, acoplamiento bajo, contratos explícitos y cambios pequeños.

## Documentos de diseño

- [Integración autoritativa de combatientes](docs/player-combat-resource-integration-v1.md): definición, registro, creación de recursos, perfiles multi-barra y rehidratación.
- [Integración temporal del combate](docs/combat-temporal-runtime-integration.md): composición del host headless, checkpoint/restauración del reloj, ciclo de vida y orden impactos→tiempo.
- [Auditoría arquitectónica](docs/architecture-audit.md): estado comprobado y siguientes fases.
- [Implementación del calculador central de estadísticas derivadas v1.0](docs/derived-statistics-implementation-v1.md): 54 salidas tipadas y trazabilidad de contribuciones.
- [Matriz autoritativa de atributos y estadísticas derivadas](docs/derived-statistics-authoritative-matrix.md): relaciones Principal/Secundaria y baseline de estadísticas.
- [Fundamentos del personaje jugador](docs/player-character-foundation.md): clases permanentes, atributos iniciales y nivel derivado.
- [Fundamentos del estado de recursos de combate](docs/combat-resource-state-foundation.md): Vitalidad segmentada, Postura y estado temporal.
- [Fundamentos de acciones y condiciones](docs/actions-and-conditions-foundation.md): precondiciones puras y evaluación ordenada.
- [Validación de solicitudes de combate](docs/combat-action-validation.md): identidad de actor/objetivo y validación sin aplicar consecuencias.
- [Aplicación de impactos de combate](docs/combat-impact-application.md): daño de Vitalidad, presión de Postura y transiciones.
- [Resolución integral de impactos](docs/combat-impact-resolution-v1.md): ofensiva, afinidad, defensa, bloqueo, resonancia, Vitalidad y Postura.
- [Presión y recuperación de Postura](docs/posture-pressure-and-recovery.md): recuperación temporal y Deuda de Impacto.
- [Decisiones funcionales de combate](docs/combat-design-decisions.md): reglas aprobadas y pendientes.
- [Muertebendita](docs/muertebendita-execution.md): elegibilidad y ejecuciones manuales.
- [Fases de jefes](docs/boss-phase-transitions.md): barras/fases y transiciones.

El GDD de Mythical Exodus compartido durante el diseño del proyecto es la referencia funcional inicial. Las decisiones técnicas detalladas se registran en docs/.
