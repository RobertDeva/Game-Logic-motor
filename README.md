# Mythical Exodus — Game Logic Motor

Motor lógico independiente para **Mythical Exodus**, un dungeon crawler / hack & slash centrado en combate de precisión, movilidad acrobática, progresión de riesgo y magia por fusión.

## Objetivo

Construir en C# un núcleo de reglas independiente de cualquier motor gráfico o interfaz. El mismo núcleo se ejecuta en pruebas automatizadas y desde un host headless; posteriormente podrá integrarse con un motor gráfico mediante adaptadores que traduzcan entradas y presenten el estado producido por el núcleo.

## Estado actual

El repositorio contiene un núcleo lógico funcional, no todavía un motor de juego completo. Entre las capacidades implementadas se encuentran:

- identidad, ciclo de vida, clases y atributos permanentes del jugador;
- 54 estadísticas derivadas tipadas, trazabilidad, grafo de dependencias y caché selectiva;
- Vitalidad segmentada, Postura, recursos de combate y perfiles de combatientes;
- cálculo ofensivo/defensivo, afinidades energéticas y resolución centralizada de impactos;
- Resonancia del Impacto, Deuda de Impacto y recuperación temporal mediante reloj lógico;
- wallet de Almas, seis pools de energía y progresión transaccional;
- persistencia JSON compartida v8, migraciones, control de revisión y outbox de impactos;
- contratos de acciones/condiciones, validación de solicitudes y sistema Nemesis;
- host headless y pruebas automatizadas.

Siguen pendientes el scheduler y la máquina de estados de acciones, la ejecución completa de acciones y sus cancelaciones, movimiento, hitboxes, colisiones, consultas espaciales, integración de todos los dominios de personaje, Event Bus de producción y guardado completo del mundo. El sistema Nemesis persiste progresión, pero la instanciación y el ciclo de vida de actores corresponden todavía al host del mundo.

Consulta [docs/architecture-audit.md](docs/architecture-audit.md) para la matriz de estado y [docs/repository-documentation-audit-2026-12-12.md](docs/repository-documentation-audit-2026-12-12.md) para los hallazgos y riesgos identificados en la auditoría documental.

## Requisitos

- .NET 8 SDK
- Git

## Estructura

- `src/MythicalExodus.Domain`: modelo de dominio y reglas.
- `src/MythicalExodus.Application`: casos de uso, puertos y coordinación.
- `src/MythicalExodus.Infrastructure`: carga de contenido y persistencia.
- `src/MythicalExodus.Headless`: host de composición y simulación sin gráficos.
- `tests/`: pruebas automatizadas.
- `docs/`: arquitectura, decisiones, especificaciones y auditorías.

## Compilar y probar

Desde la raíz del repositorio:

```bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build
```

La CI de GitHub Actions ejecuta restore, build y test con .NET 8.

## Principios

- El dominio no depende de consola, motor gráfico, archivos ni infraestructura.
- Las dependencias apuntan hacia el dominio.
- Los datos de contenido se mantienen fuera del código.
- Las reglas importantes se cubren con pruebas automatizadas.
- Se priorizan cohesión alta, acoplamiento bajo, contratos explícitos y cambios pequeños.

## Documentos rectores

- [Arquitectura](docs/architecture.md)
- [Auditoría arquitectónica](docs/architecture-audit.md)
- [Auditoría documental del 12/12/2026](docs/repository-documentation-audit-2026-12-12.md)
- [GDD baseline](docs/gdd-baseline.md)
- [Datos autoritativos y dependencias derivadas](docs/authoritative-data-and-derived-dependencies-v1.md)
- [Resolución integral de impactos](docs/combat-impact-resolution-v1.md)
- [Integración temporal del combate](docs/combat-temporal-runtime-integration.md)
- [Almacén compartido de guardado v8](docs/shared-game-save-store-v1.md)
- [Transacción atómica de progresión](docs/atomic-character-combat-transactions-v1.md)
- [Sistema Nemesis](docs/nemesis-system.md)

El GDD baseline es la referencia funcional inicial. Las decisiones técnicas y los estados de implementación se documentan en `docs/`; las especificaciones de diseño no implican por sí solas que una función esté implementada.
