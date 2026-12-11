# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** RobertDeva/Game-Logic-motor  
**Revisión:** rama main en commit 0296fe11d4a803be1aa480eee5a4ee5167b9ecfa (11 de diciembre de 2026).  
**Alcance:** estado de código y documentación comprobados. Esta auditoría distingue capacidades implementadas de dominios y mecánicas todavía ausentes.

## 1. Resultado ejecutivo

La solución conserva cuatro ensamblados de producto: Domain, Application, Infrastructure y Headless, además del proyecto de pruebas. Las dependencias de proyecto siguen la dirección prevista y ahora están protegidas por pruebas automatizadas de referencias entre ensamblados.

La arquitectura ya dispone de catálogo de propiedad, grafo de dependencias derivadas, cálculo selectivo, caché por entidad, persistencia de personaje, wallet y energías, documento de guardado compartido v8, commit atómico de personaje+wallet+combate+energías cuando existe estado energético, catálogo JSON versionado de perfiles de combatientes y modelo independiente de modificadores. Las PR #15–#32 incorporaron estas capacidades por incrementos; la PR #23 dejó los modificadores como datos declarativos sin evaluador, respetando decisiones de stacking y redondeo todavía no aprobadas.

La PR #32 validó el servicio de mutación energética con 423/423 pruebas, 0 errores y 0 warnings antes de la fusión. El workflow post-merge debe comprobarse por commit; las cifras históricas no sustituyen la CI de cada cambio.

## 2. Estado de capacidades

| Área | Estado comprobado |
|---|---|
| .NET 8 / C# 12, solución y CI | Configurados |
| Domain / Application / Infrastructure / Headless | Implementados; dependencias internas verificadas por pruebas |
| Identidad y ciclo de vida de entidades | Implementados |
| Ocho atributos permanentes y clases | Implementados |
| Estadísticas derivadas | 54 salidas tipadas, contribuciones trazables y calculador central |
| Dependencias derivadas | Grafo explícito, transitividad e invalidación selectiva |
| Caché de proyecciones | Por entidad; recalcula solo salidas afectadas |
| Recursos de combate | Vitalidad segmentada y Postura independientes |
| Registro de combatientes | Jugador, enemigos y jefes; perfiles multi-barra |
| Resolución de impactos | Coordinador central con ofensiva, afinidad, defensa, resonancia y consumidores |
| Tiempo de combate | Reloj lógico, recuperación de Postura y descarga de Deuda |
| Persistencia de combate | JSON compartido, esquema v8, migraciones v1–v7 |
| Persistencia de personaje | Identidad, clase, baseline, atributos actuales y ciclo de vida |
| Wallet de Almas | Saldo inmutable, revisión, persistencia v8 y débito transaccional con progresión |
| Estado runtime de energías | PlayerEnergyState inmutable, seis pools, persistencia v8, PlayerEnergyStateService y CAS por revisión |
| Transacción de progresión | Commit conjunto de personaje+wallet+combate+energías cuando existe PlayerEnergyState; compare-and-swap de todos los snapshots |
| Catálogo de perfiles de combate | JSON versionado y validado; sin valores de balance codificados en la infraestructura |
| Propiedad de datos | Catálogo único, guard runtime y pruebas de encapsulación/rutas actuales |
| Modificadores | Descripciones inmutables y colección independiente; evaluación deliberadamente pendiente |
| Scheduler y máquina de estados de acciones | Pendientes |
| Hitboxes, colisiones y consultas geométricas | Pendientes |
| Movimiento y evasión espaciales | Pendientes |
| Estado runtime de energías | PlayerEnergyState implementado y persistido en v8; incluido en compare-and-swap de progresión cuando existe estado |
| Guardado integral de todos los dominios y del mundo | Pendiente |
| Coste de progresión | ProgressionCostCalculator aplica el 90 % del coste original por nivel y conserva la curva base para trazabilidad |
| Débito de progresión | Integrado en PurchaseAttributePoint; coste calculado desde el nivel objetivo |
| Event Bus de producción y persistencia mundial | Pendientes |

## 3. Propiedad de datos y consistencia

El catálogo actual declara propietarios solo para datos que ya tienen dueño concreto:

- PlayerCharacter: identidad, clase, baseline, atributos permanentes y ciclo de vida.
- ICombatTemporalStateStore: participación, Vitalidad, Postura, Deuda de Impacto y checkpoint de tiempo lógico.
- SoulWallet: saldo de Almas y revisión.
- PlayerEnergyState: seis pools de energía, máximos, cantidades actuales, desbloqueos y revisión; PlayerEnergyStateService coordina sus transiciones runtime.

El guard valida estas declaraciones en las rutas actuales del registro de combatientes, la actualización de perfil, la participación y la operación conjunta de personaje+combate. La operación de progresión conjunta solo debe cambiar atributos: clase, identidad, baseline inicial y ciclo de vida deben permanecer invariantes. Cuando existe PlayerEnergyState, la progresión valida su revisión y máximos derivados; las mutaciones runtime pasan por PlayerEnergyStateService y TryUpdateEnergyState con compare-and-swap. Los nuevos dominios deben declarar su propietario cuando existan; no se asignan propietarios ficticios a inventario, equipo, habilidades o mundo.

La atomicidad actual de progresión usa una sola escritura durable y revisiones esperadas para personaje, wallet y combate; si existe PlayerEnergyState, también confirma sus seis pools en esa escritura. Equipo, inventario, habilidades, efectos y otros dominios todavía no forman parte de esa operación. La atomicidad de impactos sigue siendo por impacto individual, no por lote global de paso.

## 4. Estadísticas y composición

DerivedStatisticsCalculator continúa siendo la autoridad matemática para las 54 estadísticas base. El grafo obtiene las dependencias de las trazas reales de contribución y añade dependencias derivadas explícitas para energías fusionadas y altura de salto. La caché conserva valores no afectados y reconstruye proyecciones desde atributos autoritativos.

ProgressionCostCalculator implementa el 90 % uniforme del coste original por nivel y conserva la curva base. El modelo StatModifier/StatModifierSet transporta descripciones inmutables fuera de los atributos permanentes. No se debe añadir un evaluador hasta aprobar orden de operaciones, acumulación, exclusiones, overrides, límites y redondeo. Tampoco se deben alterar fórmulas o balance como parte de una refactorización arquitectónica.

## 5. Persistencia y restauración

El documento JSON compartido v8 conserva personajes jugadores, wallets de Almas, PlayerEnergyState y estado temporal de combate en una misma escritura atómica. Las proyecciones estadísticas no sustituyen sus fuentes autoritativas. La restauración del combate exige reconstruir definiciones desde el sistema propietario y adjuntarlas sin reinicializar recursos, Deuda, revisión ni reloj. PlayerEnergyState participa en la transacción de progresión cuando existe; las mutaciones runtime ordinarias usan compare-and-swap y no pueden cambiar máximos. Las partidas antiguas sin ese estado conservan una ruta compatible hasta inicializarlo.

Límites vigentes: el store es de una instancia/proceso; cada mutación reescribe el documento completo; la outbox ofrece entrega al menos una vez y los sinks externos necesitan idempotencia durable. El documento no representa todavía una partida completa del mundo.

## 6. Orden de trabajo restante

1. Completar las rutas de propiedad y pruebas de encapsulación cuando se incorporen nuevos dominios.
2. Validar la tasa neta de ingresos para el objetivo de 40–60 horas al nivel 100 y simular recompensas de enemigos normales/especiales; no cambiar la curva sin aprobación.
3. Añadir snapshots autoritativos de equipo, inventario, habilidades y efectos solo cuando esos dominios estén definidos; integrar cada uno en transacciones concretas que los modifiquen.
4. Extender transacciones a otras operaciones compuestas concretas con participantes explícitos; progresión y commit de impacto ya tienen límites atómicos propios. No introducir una transacción global para todo el juego.
5. Ampliar el catálogo versionado a los nuevos tipos de contenido cuando sus modelos estén definidos.
6. Implementar scheduler determinista y máquina de estados de acciones sobre contratos ya existentes.
7. Integrar resolución espacial, movimiento y sistemas de mundo por subsistemas, con pruebas headless.

Cada fase debe conservar las reglas aprobadas y demostrar sus invariantes mediante pruebas automatizadas y CI antes de integrarse.

## 7. Límites arquitectónicos

- La outbox es al menos una vez, no exactamente una vez.
- El store JSON no ofrece coordinación entre procesos o instancias independientes.
- La caché de estadísticas es una proyección reconstruible, no un repositorio autoritativo.
- El catálogo de propiedad y las pruebas de ensamblados son controles explícitos, no interceptación universal de toda escritura.
- Los sinks headless no constituyen por sí solos un Event Bus de producción.
- No existe todavía guardado integral de mundo/personajes ni ciclo completo de acciones.
