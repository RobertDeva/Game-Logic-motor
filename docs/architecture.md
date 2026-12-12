# Arquitectura de Mythical Exodus

**Estado de referencia:** implementación comprobada en `main`, commit `bfc6dc480bbc66705af3ac99dc913f88f91390fd` (11 de diciembre de 2026). Esta página describe la arquitectura implementada; las capacidades pendientes se identifican expresamente.

## Objetivo arquitectónico

El motor lógico es un núcleo de reglas independiente de cualquier motor gráfico. Debe poder ejecutarse en pruebas automatizadas y en un host headless. Un futuro adaptador de Unity, Unreal, Godot u otro host traducirá entradas físicas/presentación a contratos del motor y representará los resultados; no será propietario de las reglas ni podrá sustituir el estado autoritativo.

## Capas y responsabilidades

### Domain — núcleo de reglas

Contiene entidades, objetos de valor, invariantes, contratos y cálculos de dominio. No referencia otros proyectos de la solución ni conoce JSON, archivos, reloj de pared, consola, interfaz gráfica o motor de juego.

### Application — casos de uso y coordinación

Coordina operaciones del juego, administra composición de perfiles, define puertos y coordina los límites transaccionales disponibles. Depende de Domain. No implementa persistencia concreta ni presentación.

### Infrastructure — adaptadores externos

Implementa carga/validación de contenido y persistencia concreta. Puede depender de Application y Domain, nunca al revés. La implementación actual utiliza JSON y almacenamiento local.

### Headless — host de composición

Compone el almacén compartido, reloj lógico, coordinadores y consumidores de observación. Proporciona un runtime de combate sin gráficos para pruebas y simulación manual. No debe convertirse en propietario de reglas de dominio.

### Tests

Prueban reglas, contratos, coordinación, persistencia, migraciones y límites arquitectónicos sin requerir un motor gráfico. Las pruebas deterministas usan tiempo y entradas explícitas.

## Dirección de dependencias

```text
Headless ───────► Application ───────► Domain
    │                  ▲
    └────► Infrastructure ───────────► Domain
```

Las referencias entre proyectos siguen esta dirección. Las pruebas verifican los límites de ensamblados.

## Tiempo y simulación

El runtime headless usa un reloj lógico manual y una frecuencia positiva de ticks por segundo suministrada por el host. Las reglas de combate no consultan el reloj de pared.

El host avanza el reloj y persiste el checkpoint lógico antes de resolver el lote de impactos. El runtime procesa los impactos en el orden determinista que entrega el llamador y, si todo el lote se resuelve correctamente, ejecuta una pasada temporal de recuperación de Postura y descarga de Deuda de Impacto.

La atomicidad no es global para el paso:
- cada impacto tiene su propio commit atómico, identificado por ImpactId;
- un impacto posterior fallido no revierte impactos anteriores ya confirmados;
- la fase temporal es posterior al lote y no se ejecuta cuando el lote devuelve un fallo;
- la pasada temporal confirma por combatiente; los conflictos se informan y pueden reintentarse sin repetir impactos;
- el checkpoint del reloj ya avanzado no se revierte automáticamente si el lote falla.

El host integrador debe respetar estas garantías y no tratar un fallo de lote como prueba de que no se aplicó ningún impacto. Véase [Integración temporal del combate](combat-temporal-runtime-integration.md).

## Datos autoritativos y proyecciones

La solución declara propietarios para los datos que ya tienen un dueño implementado: personaje jugador, estado temporal de combate, wallet de Almas y estado runtime de energías. El catálogo valida unicidad de las declaraciones y DataOwnershipGuard comprueba los límites de propietario en las rutas actuales; no intercepta mágicamente todas las escrituras del proceso.

Las estadísticas derivadas se calculan desde los atributos permanentes mediante un calculador central de 54 salidas tipadas. Un grafo de dependencias permite invalidación selectiva y DerivedStatisticsProjectionCache mantiene proyecciones reconstruibles por entidad. La caché no es una fuente autoritativa ni sustituye el guardado de sus entradas.

StatModifier y StatModifierSet representan modificadores declarativos inmutables. La evaluación/composición de modificadores permanece pendiente mientras no se aprueben sus reglas de stacking, prioridad, duración, expiración y redondeo.

## Persistencia actual

HeadlessCombatRuntime comparte una instancia de JsonCombatTemporalStateStore a través de los puertos de combate, personaje, wallet y energías. El documento JSON activo es el esquema v8 e incluye:
- checkpoint de tiempo lógico y tasa de ticks;
- combatientes, recursos y estado temporal;
- IDs de impactos comprometidos y outbox pendiente;
- personajes jugadores, baseline y atributos actuales;
- wallets de Almas;
- los seis pools de energía del jugador y sus desbloqueos.

La escritura crea un archivo temporal en el mismo directorio, fuerza el contenido al disco y reemplaza el destino. El control de concurrencia y los bloqueos se limitan a una instancia del almacén dentro de un proceso. No hay coordinación entre procesos o instancias independientes.

La transacción de progresión puede confirmar personaje, wallet, estado de combate y PlayerEnergyState cuando existe, en una sola escritura durable con snapshots esperados y control de revisión. Esto no constituye un guardado integral de partida o del mundo.

## Capacidades implementadas

- Identidad, ciclo de vida y modelo de personaje jugador con atributos permanentes.
- Cálculo central de 54 estadísticas derivadas, contratos tipados, trazabilidad e invalidación selectiva.
- Estado de Vitalidad segmentada y Postura independiente.
- Perfiles de combatientes y composición de estadísticas/recursos para jugador, enemigos y jefes.
- Cálculo ofensivo, afinidades energéticas, cálculo defensivo y resolución central de impactos.
- Resonancia del Impacto, Deuda de Impacto y recuperación temporal de Postura.
- Validación de solicitudes de combate y contratos genéricos de condiciones puras.
- Wallet de Almas, estado runtime de seis energías y transacción de progresión.
- Persistencia JSON compartida v8, migraciones y outbox de impactos.
- Sistema Nemesis para progresión, persistencia de rango/estado y registro de presencia runtime dentro de una instancia.
- Host headless y pruebas automatizadas de dominio, aplicación, infraestructura y arquitectura.

La existencia de una especificación o catálogo de diseño no significa que todos sus comportamientos estén ejecutados por el runtime. Cada documento de subsistema debe distinguir el contrato implementado de la integración pendiente.

## Límites actuales

Siguen pendientes, entre otros:
- scheduler de acciones y ciclo continuo de juego;
- máquina de estados de acciones, fases, cancelaciones e interrupciones;
- ejecución completa de acciones, costes y reservas de recursos;
- detección espacial, hitboxes, colisiones, movimiento y consultas geométricas;
- integración de esquivas, saltos, desvíos y ventanas temporales con el runtime;
- aplicación/evaluación de modificadores de estadísticas;
- integración de energías con acciones, Artes, consumibles, misiones y puntos de descanso;
- instanciación y ciclo de vida de actores Nemesis por el host del mundo;
- Event Bus de producción y sinks duraderos de producción;
- guardado completo de personaje, dominios y mundo;
- almacenamiento multiinstancia/multiproceso.

## Decisiones iniciales que ya no describen el estado actual

Las fórmulas de daño, afinidad, defensa, Vitalidad/Postura y Resonancia del Impacto ya tienen implementaciones y pruebas. Por tanto, no deben describirse como trabajo no codificado. La separación entre validación de acciones y resolución sigue vigente: la resolución de impactos no equivale a tener un scheduler ni un ciclo completo de ejecución de acciones.

## Referencias

- [Auditoría arquitectónica y matriz de estado](architecture-audit.md)
- [Integración temporal del combate](combat-temporal-runtime-integration.md)
- [Resolución integral de impactos](combat-impact-resolution-v1.md)
- [Datos autoritativos y dependencias derivadas](authoritative-data-and-derived-dependencies-v1.md)
- [Almacén compartido de guardado](shared-game-save-store-v1.md)
- [Transacción atómica de progresión](atomic-character-combat-transactions-v1.md)
