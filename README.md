# Mythical Exodus — Game Logic Motor

Motor lógico independiente para **Mythical Exodus**, un dungeon crawler / hack & slash centrado en combate de precisión, movilidad acrobática, progresión de riesgo y magia por fusión.

## Objetivo

Construir en C# un núcleo de reglas de juego independiente de cualquier motor gráfico o interfaz. El mismo núcleo deberá poder ejecutarse en pruebas automatizadas y desde un host headless, y posteriormente integrarse con un motor gráfico sin incorporar dependencias de este.

## Estado actual (13 de diciembre de 2026)

El repositorio contiene un núcleo lógico en desarrollo, con sistemas de dominio, aplicación, persistencia y un host headless probados mediante CI. Entre las capacidades integradas se encuentran identidad/ciclo de vida del jugador, clases y atributos, 54 estadísticas derivadas, grafo de dependencias y caché selectiva, recursos de combate, perfiles de combatientes, cálculo y resolución central de impactos, Resonancia del Impacto y Deuda, reloj y procesamiento temporal, wallet de Almas, seis pools de energía, progresión transaccional, persistencia compartida JSON v8, contratos y validación de acciones, y sistema Nemesis.

En combate ya están integrados el modelo temporal de acciones, el scheduler determinista de encuentro, la concurrencia declarada, las colas/cancelaciones basadas en ventanas explícitas y la validación de impactos programados contra las ventanas activas de hitbox. El `CombatActionInputRouter` conecta comandos normalizados y solicitudes de acción con el scheduler del runtime headless. La entrada `Block` se interpreta por tick, se programa sin duplicar acciones activas/pendientes y su intent llega al impacto programado; el runtime comprueba la fase real de Block y resuelve la respuesta antes del coordinador central.

La base espacial autoritativa ya incorpora posiciones, orientación planar, velocidad por tick y perfiles de movimiento raíz deterministas conectados al reloj/scheduler headless. Siguen pendientes la lectura de dispositivos físicos y sus bindings, locomoción libre, contenido definitivo de movimiento, hitboxes físicas, consultas geométricas y colisiones, generación de candidatos de impacto por contacto real, esquiva y salto espaciales, empuje COMBAT-006, contraataques contextuales y la validación integral del ciclo de combate. El estado espacial aún no se persiste. El documento compartido v8 no es un guardado completo de partida o mundo; Nemesis tampoco implica todavía un ciclo de vida completo de actores del mundo.

Consulta [docs/combat-spatial-movement-v1.md](docs/combat-spatial-movement-v1.md) para el contrato espacial implementado, [docs/architecture-audit.md](docs/architecture-audit.md) para la matriz de capacidades comprobadas y [docs/repository-documentation-audit-2026-12-13.md](docs/repository-documentation-audit-2026-12-13.md) para el alcance, evidencias y pendientes de esta revisión.

## Requisitos

- .NET 8 SDK
- Git

## Estructura

- `src/MythicalExodus.Domain`: modelo de dominio y reglas puras.
- `src/MythicalExodus.Application`: casos de uso y coordinación del juego.
- `src/MythicalExodus.Infrastructure`: carga y adaptación de datos externos.
- `src/MythicalExodus.Headless`: punto de entrada de consola para pruebas manuales.
- `tests/`: pruebas automatizadas.
- `docs/`: arquitectura, decisiones y especificación funcional.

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

- [Arquitectura de datos autoritativos y dependencias derivadas v1.0](docs/authoritative-data-and-derived-dependencies-v1.md): catálogo de propiedad actual, grafo de invalidación selectiva y secuencia de integración.

- [Persistencia del personaje jugador v1.0](docs/player-character-persistence-v1.md): puerto de persistencia, esquema JSON versionado, restauración del baseline y límites del guardado actual.

- [Almacén compartido de guardado v1.0](docs/shared-game-save-store-v1.md): documento JSON v8 que conserva personajes, wallets de Almas, estado runtime de energías y estado temporal de combate.

- [Transacción atómica de progresión, wallet y combate v1.0](docs/atomic-character-combat-transactions-v1.md): commit conjunto de atributo, débito de Almas y recursos con control de revisión.

- [Catálogo versionado de perfiles de combatientes v1.0](docs/versioned-combatant-content-catalog-v1.md): perfiles inmutables JSON para enemigos/jefes y validación de contenido sin fijar balance.

- [Límites de propiedad de datos v1.0](docs/data-ownership-enforcement-v1.md): propietarios únicos, guard runtime y pruebas de encapsulación.
- [Persistencia de la wallet de Almas v1.0](docs/soul-wallet-persistence-v1.md): saldo autoritativo inmutable, revisiones y guardado JSON v8 con migraciones compatibles desde esquemas anteriores.
- [Verificación de límites arquitectónicos v1.0](docs/architecture-boundary-enforcement-v1.md): pruebas automatizadas de dependencias entre ensamblados y rutas actuales de escritura.

- [Modificadores independientes de atributos v1.0](docs/independent-stat-modifiers-v1.md): modificadores ordenados, trazables y separados de atributos permanentes.

## Documentos de diseño

- [Implementación del calculador central de estadísticas derivadas v1.0](docs/derived-statistics-implementation-v1.md): contrato, curva aislada, 54 salidas tipadas, trazabilidad de contribuciones y pruebas automatizadas.
- [Balance matemático de atributos y estadísticas derivadas v1.0](docs/derived-statistics-balance-v1.md): baseline activo de fórmulas, presupuestos, límites y simulación analítica; conserva la matriz autoritativa y evita duplicar los calculadores de combate existentes.

- [Propuesta de curvas y simulación de estadísticas derivadas](docs/derived-statistics-curve-proposal-and-simulation.md): perfil candidato de cinco tramos, validaciones matemáticas y simulación inicial de clases.
- [Matriz autoritativa de atributos y estadísticas derivadas](docs/derived-statistics-authoritative-matrix.md): encuesta original recuperada, relaciones Principal/Secundaria, valores base, historial de curvas y auditoría de implementación.
- [Modelo de crecimiento de atributos y estadísticas derivadas](docs/derived-statistics-growth-model.md): valores base establecidos, curva matemática anterior, nueva arquitectura de soft caps inspirada en Elden Ring, objetivos provisionales de Vitalidad, escala independiente de enemigos y pendientes de balance.
- [GDD baseline](docs/gdd-baseline.md): referencia funcional inicial.
- [Fundamentos del personaje jugador](docs/player-character-foundation.md): clases permanentes, atributos iniciales, nivel derivado y límites de la primera implementación.
- [Política de coste de progresión v1.0](docs/progression-cost-policy-v1.md): curva original, reducción uniforme aprobada del 10 %, redondeo por nivel y totales acumulados.
- [Fundamentos del estado de recursos de combate](docs/combat-resource-state-foundation.md): Vitalidad segmentada y Postura separada, con transiciones inmutables validadas.
- [Estado runtime de energías del jugador v1.0](docs/player-energy-runtime-state-v1.md): Aura, Maná, Prana y energías superiores, con gasto inmutable, desbloqueos y reposición explícita.
- [Auditoría arquitectónica](docs/architecture-audit.md): estado comprobado del núcleo y secuencia de construcción pendiente.
- [Fundamentos de acciones y condiciones](docs/actions-and-conditions-foundation.md): precondiciones puras, evaluación ordenada y validación sin efectos secundarios.
- [Validación de solicitudes de combate](docs/combat-action-validation.md): snapshots explícitos, identidad de actor/objetivo y validación de solicitudes sin aplicar consecuencias.
- [Aplicación de impactos de combate](docs/combat-impact-application.md): transición inmutable de daño de Vitalidad y presión de Postura, overflow entre barras y límites de recursos.
- [Sistema de resurrección](docs/player-resurrection-system.md): cargas, decisión voluntaria tras golpe mortal, debuff temporal configurable, Game Over y retorno al último punto de descanso.
- [Escala de encuentros y perfiles de combate](docs/combat-encounter-benchmarks.md): rangos de Vitalidad hasta 70.000 PV, bandas de DPS efectivo, duración objetivo de jefes, perfiles de ataque, alcances, velocidades, resistencias, vulnerabilidades y criterios de calibración.
- [Cálculo ofensivo](docs/offensive-damage-calculation.md): curvas de atributos v1.0, escalado explícito por componente y bonificación universal de Voluntad.
- [Cálculo defensivo](docs/defensive-damage-calculation.md): defensa plana, resistencia por tipo derivada de Resistencia, límites configurables, vulnerabilidades e inmunidades.
- [Afinidades energéticas](docs/energy-affinity-system.md): matriz dirigida de seis energías, relaciones recíprocas y multiplicadores confirmados.
- [Presión y recuperación de Postura](docs/posture-pressure-and-recovery.md): conversión directa Vitalidad→Postura, resonancia de bloqueos, recuperación temporal y descarga de Deuda mediante reloj lógico; el scheduler y el runtime headless ya están integrados; la simulación espacial y la validación con contenido real siguen pendientes.
- [Integración temporal del combate](docs/combat-temporal-runtime-integration.md): composición del host headless, checkpoint/restauración del reloj, ciclo de vida de combatientes y orden impactos→tiempo.
- [Integración autoritativa de combatientes](docs/player-combat-resource-integration-v1.md): definición, registro, creación de recursos, perfiles multi-barra y rehidratación.
- [Resolución integral de impactos](docs/combat-impact-resolution-v1.md): flujo central para ataques normales, Artes de Combate y ataques enemigos, con ofensiva, afinidad, defensa, bloqueos, resonancia, Vitalidad, Postura y consumidores.
- [Arquitectura de coordinación y contratos](docs/calculation-coordination-architecture-v1.md): separación de calculadores, coordinadores de caso de uso, contratos tipados y consumidores.
- [Decisiones funcionales de combate](docs/combat-design-decisions.md): registro autoritativo de reglas aprobadas y pendientes.
- [Modelo de Resonancia del Impacto y Deuda de Impacto](docs/posture-impact-resonance-model.md): especificación matemática integrada al coordinador central de impactos, con descarga temporal y persistencia JSON por archivo; la coordinación temporal y el host headless están integrados; faltan integración espacial y validación jugable amplia.
- [Muertebendita](docs/muertebendita-execution.md): elegibilidad y ejecuciones manuales de enemigos normales y resistentes.
- [Fases de jefes](docs/boss-phase-transitions.md): 3–5 barras/fases, retención del 40 % de Postura y ventanas vulnerables/invulnerables.
- [Expansión de conceptos y sistemas](docs/post-gdd-expansion-candidates.md): propuestas posteriores al GDD, incluidas exploración, misiones adaptativas, monturas, jefes colosos, reputación territorial, memoria histórica, eventos, facciones, entidades reactivas, misiones dinámicas y poblaciones simuladas de asentamientos, fauna y enemigos. Las ideas permanecen separadas del baseline hasta su aprobación.

- [Calculadora de Resonancia del Impacto](src/MythicalExodus.Domain/Combat/ImpactResonanceCalculator.cs): cálculo puro de colisión, absorción estructural, distribución de bloqueo y Deuda de Impacto.
- [Conversión Vitalidad→Postura](src/MythicalExodus.Domain/Combat/VitalityPostureConversionCalculator.cs): conversión proporcional 1:1 por porcentaje de Vitalidad máxima perdida.
- [Composición de presión postural](src/MythicalExodus.Domain/Combat/CombatPosturePressureComposer.cs): combina el canal de daño directo efectivo a Vitalidad y el canal físico bloqueado; el coordinador central lo invoca una sola vez.

- [Integración del arte de espada larga v3.0](docs/longsword-art-v3-integration.md): catálogo versionado de 32 movimientos, seis guardias, perfiles locomotores, geometría de referencia y reglas de transición.
- [Runtime defensivo compartido v1.0](docs/shared-defensive-combat-runtime-v1.md): comandos comunes para todas las artes marciales, especificación común de bloqueo, desvío, esquiva, salto y contraataques contextuales; la implementación compartida sigue parcial.

## Documento rector

El GDD de Mythical Exodus compartido durante el diseño del proyecto es la referencia funcional inicial. Las decisiones técnicas detalladas se registrarán en `docs/`.
