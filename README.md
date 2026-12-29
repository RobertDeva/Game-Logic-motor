# Mythical Exodus — Game Logic Motor

Motor lógico independiente para **Mythical Exodus**, un dungeon crawler / hack & slash centrado en combate de precisión, movilidad acrobática, progresión de riesgo y magia por fusión.

## Objetivo

Construir en C# un núcleo de reglas de juego independiente de cualquier motor gráfico o interfaz. El mismo núcleo debe ejecutarse en pruebas automatizadas y desde un host headless, y posteriormente integrarse con un motor gráfico sin incorporar dependencias de este.

## Estado actual (17 de diciembre de 2026; rama de trabajo SAVE-01 / PR #96)

Este README describe la rama `feature/headless-combat-encounter-restart-v1`. SAVE-01 está implementado y probado en esta rama, pero PR #96 continúa abierta, en borrador y sin fusionar; por tanto, estas capacidades no deben atribuirse todavía a `main`.

El repositorio contiene un núcleo lógico en desarrollo con sistemas de dominio, aplicación, infraestructura de persistencia y un host headless. La base incluye identidad/ciclo de vida del jugador, clases y atributos, 54 estadísticas derivadas, grafo de dependencias y caché selectiva, recursos de combate, perfiles de combatientes, cálculo y resolución central de impactos, Resonancia del Impacto y Deuda, reloj y procesamiento temporal, wallet de Almas, seis pools de energía, progresión transaccional, contratos/validación de acciones y sistema Nemesis.

La rama incorpora dos rutas de persistencia claramente separadas. El runtime modular SAVE-01 utiliza archivos `.sav` JSON por slot, snapshots completos de cuatro dominios player-owned (personajes, Almas, energías y supervivencia Vitalidad/Postura), commits atómicos y compare-and-swap por revisión. Todas las operaciones de repositorio player-owned comparten el gate del runtime con los commits de descanso y progresión, evitando escrituras intercaladas durante la captura del snapshot. La compra de atributos conserva clase/baseline/lifecycle, incrementa un único atributo y exige un débito revisionado de Almas; se rechaza durante combate o sin autorización de descanso. La eliminación modular de un personaje retira en el mismo agregado sus registros asociados de Almas, energía y supervivencia, y se bloquea mientras siga registrado en combate. Los constructores JSON/SQLite heredados siguen disponibles como rutas de compatibilidad; SQLite no es el backend de la ruta modular nueva. Los catálogos y assets authored/static permanecen en JSON. Ninguna de estas rutas representa todavía un guardado integral del mundo ni incluye persistencia espacial de enemigos.

### Combate

El runtime integra líneas temporales y scheduler determinista por encuentro, concurrencia declarada, colas/cancelaciones por ventanas explícitas, entrada normalizada mediante CombatActionInputRouter e interpretación de Block. La base espacial incluye estado decimal autoritativo, orientación planar y perfiles de movimiento raíz deterministas.

También están implementados los componentes de geometría arma-cuerpo y arma-arma, detección de contactos y cinemática, muestreo adaptativo de barridos, tracks de poses y resolución determinista de choques. El catálogo authored de espada larga contiene 32 movimientos y 1,354 keyframes exactos a 60 Hz.

La evidencia de integración debe leerse con precisión:
- PR #73 prueba la resolución runtime de un choque entre dos tracks activos de armas.
- PR #74 prueba un intercambio corto entre dos jugadores: el primer impacto utiliza contacto geométrico arma-cuerpo; el bloqueo evita daño a Vitalidad y aplica presión de Postura; el contraataque espera a que termine el bloqueo comprometido y después daña mediante la ruta de impacto programado. No se afirma que el segundo impacto use otro barrido geométrico.
- PR #77 incorpora cuatro escenarios integrados para transiciones de jefe, ejecuciones/Nemesis, derrota/resurrección y un lote ordenado de 32 impactos con reintento de outbox sin duplicación.

Estos avances no equivalen todavía a un combate completo de principio a fin ni a la simulación integral del mundo.

### Trabajo abierto

Siguen pendientes, entre otros aspectos, locomoción libre, esquiva/salto espaciales completos, política de mezcla de root motion, integración geométrica amplia para todas las rutas de impacto, binds persistentes y sus continuaciones, contraataques contextuales, efectos de estado, repertorios marciales completos conectados a progresión, guardado espacial, Event Bus de producción y simulación integral del mundo.

La PR #78 está integrada en `main` (merge `7c8db946a9227c001a179a212f59422fb23feb69`). La PR #96 añade el runtime modular SAVE-01 en esta rama y permanece abierta, en borrador y sin fusionar. El sink headless limita su historial diagnóstico a los 256 resultados más recientes y conserva IDs de deduplicación solo mientras los impactos esperan ACK durable; tras confirmar la outbox, libera el ID. La CI de la PR (#720) y la integración posterior en `main` (#723) finalizaron correctamente. Esta retención acotada no convierte el sink headless en un Event Bus de producción.

Consulta:
- [Arquitectura](docs/architecture.md) para capas, responsabilidades y límites.
- [Auditoría arquitectónica](docs/architecture-audit.md) para capacidades comprobadas.
- [Auditoría documental SAVE-01 (17 de diciembre de 2026)](docs/repository-documentation-audit-2026-12-17-save-01-branch.md) para la reconciliación de la documentación con la rama PR #96.
- [Matriz completa de validación](docs/complete-mechanics-validation-matrix.md) para cobertura y campaña pendiente.
- [Auditoría documental actual](docs/repository-documentation-audit-2026-12-13-current-main.md) para discrepancias y decisiones de esta reconciliación.
- [Movimiento espacial](docs/combat-spatial-movement-v1.md), [reconstrucción histórica de espada larga](docs/longsword-motion-source-reconstruction-v1.md), [tracks de espada larga](docs/longsword-animation-design-v1.md) y [reglas de choque entre armas](docs/weapon-clash-resolution-rules-v1.md) para los contratos de combate específicos.

## Requisitos

- .NET 8 SDK
- Git

## Estructura

- src/MythicalExodus.Domain: modelo de dominio y reglas puras.
- src/MythicalExodus.Application: casos de uso y coordinación del juego.
- src/MythicalExodus.Infrastructure: carga/validación de contenido y persistencia.
- src/MythicalExodus.Headless: host headless para simulación.
- tests/: pruebas automatizadas.
- docs/: arquitectura, decisiones y especificaciones funcionales.

## Compilar y probar

Desde la raíz del repositorio:

```bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build
```

## Principios

- El dominio no depende de consola, motor gráfico, archivos ni infraestructura.
- Las dependencias apuntan hacia el dominio.
- Los datos de contenido se mantienen fuera del código.
- Las reglas importantes se cubren con pruebas automatizadas.
- Se priorizan cohesión alta, acoplamiento bajo, contratos explícitos y cambios pequeños.

## Documentos de arquitectura y datos

- [Arquitectura de datos autoritativos y dependencias derivadas v1.0](docs/authoritative-data-and-derived-dependencies-v1.md)
- [Persistencia del personaje jugador v1.0](docs/player-character-persistence-v1.md)
- [Almacén compartido de guardado v1.0](docs/shared-game-save-store-v1.md)
- [Persistencia SQLite legacy con slots v1.0](docs/sqlite-game-save-storage-v1.md)
- [Sistema de guardado independiente y contrato transaccional v1](docs/independent-save-system-contract-v1.md)
- [Política SAVE-01 de guardado seguro y combate no recuperable](docs/safe-combat-save-policy-v1.md)
- [Bloqueos del ciclo de vida SAVE-01](docs/save-01-host-lifecycle-contract-v1.md)
- [Transacción atómica de progresión, wallet y combate v1.0](docs/atomic-character-combat-transactions-v1.md)
- [Catálogo versionado de perfiles de combatientes v1.0](docs/versioned-combatant-content-catalog-v1.md)
- [Límites de propiedad de datos v1.0](docs/data-ownership-enforcement-v1.md)
- [Persistencia de la wallet de Almas v1.0](docs/soul-wallet-persistence-v1.md)
- [Verificación de límites arquitectónicos v1.0](docs/architecture-boundary-enforcement-v1.md)
- [Modificadores independientes de atributos v1.0](docs/independent-stat-modifiers-v1.md)

## Documentos de diseño

- [Implementación del calculador central de estadísticas derivadas v1.0](docs/derived-statistics-implementation-v1.md)
- [Balance matemático de atributos y estadísticas derivadas v1.0](docs/derived-statistics-balance-v1.md)
- [Propuesta de curvas y simulación de estadísticas derivadas](docs/derived-statistics-curve-proposal-and-simulation.md)
- [Matriz autoritativa de atributos y estadísticas derivadas](docs/derived-statistics-authoritative-matrix.md)
- [Modelo de crecimiento de atributos y estadísticas derivadas](docs/derived-statistics-growth-model.md)
- [GDD baseline](docs/gdd-baseline.md)
- [Fundamentos del personaje jugador](docs/player-character-foundation.md)
- [Política de coste de progresión v1.0](docs/progression-cost-policy-v1.md)
- [Fundamentos del estado de recursos de combate](docs/combat-resource-state-foundation.md)
- [Estado runtime de energías del jugador v1.0](docs/player-energy-runtime-state-v1.md)
- [Fundamentos de acciones y condiciones](docs/actions-and-conditions-foundation.md)
- [Validación de solicitudes de combate](docs/combat-action-validation.md)
- [Aplicación de impactos de combate](docs/combat-impact-application.md)
- [Sistema de resurrección](docs/player-resurrection-system.md)
- [Escala de encuentros y perfiles de combate](docs/combat-encounter-benchmarks.md)
- [Cálculo ofensivo](docs/offensive-damage-calculation.md)
- [Cálculo defensivo](docs/defensive-damage-calculation.md)
- [Afinidades energéticas](docs/energy-affinity-system.md)
- [Presión y recuperación de Postura](docs/posture-pressure-and-recovery.md)
- [Integración temporal del combate](docs/combat-temporal-runtime-integration.md)
- [Integración autoritativa de combatientes](docs/player-combat-resource-integration-v1.md)
- [Resolución integral de impactos](docs/combat-impact-resolution-v1.md)
- [Arquitectura de coordinación y contratos](docs/calculation-coordination-architecture-v1.md)
- [Decisiones funcionales de combate](docs/combat-design-decisions.md)
- [Modelo de Resonancia del Impacto y Deuda de Impacto](docs/posture-impact-resonance-model.md)
- [Muertebendita](docs/muertebendita-execution.md)
- [Fases de jefes](docs/boss-phase-transitions.md)
- [Expansión de conceptos y sistemas](docs/post-gdd-expansion-candidates.md)
- [Integración del arte de espada larga v3.0](docs/longsword-art-v3-integration.md)
- [Runtime defensivo compartido v1.0](docs/shared-defensive-combat-runtime-v1.md)

## Documento rector

El GDD de Mythical Exodus compartido durante el diseño del proyecto es la referencia funcional inicial. Las decisiones técnicas detalladas se registran en docs/.
