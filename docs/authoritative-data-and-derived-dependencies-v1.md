# Arquitectura de datos autoritativos y dependencias derivadas — v1.0

**Proyecto:** Mythical Exodus  
**Repositorio:** RobertDeva/Game-Logic-motor  
**Estado:** catálogo de propiedad (PR #15), caché/cálculo selectivo (PR #16), persistencia de personaje y wallet, documento compartido v8 con energías (PR #29), transacción de progresión que incluye PlayerEnergyState cuando existe (PR #30) y servicio de mutación energética con compare-and-swap (PR #32) implementados. CI .NET 8 de PR #32: 423/423 pruebas aprobadas, 0 errores y 0 warnings. El guardado integral del mundo y las transacciones para otros dominios siguen siendo fases posteriores.

## 1. Objetivo

Establecer una regla verificable para dos preguntas que deben tener respuesta antes de ampliar los subsistemas:

1. ¿Qué componente es la autoridad para modificar cada dato?
2. ¿Qué proyecciones derivadas quedan obsoletas cuando cambia un dato autoritativo?

Esta base no reemplaza entidades, calculadores, contratos de consumidores ni el almacén temporal existentes. Añade metadatos explícitos para poder evolucionarlos sin duplicar propiedad ni recalcular indiscriminadamente.

## 2. Capas de datos

| Clase | Significado | Política |
|---|---|---|
| Autoritativo | Dato cuya modificación tiene un único dueño | Se modifica mediante el dueño del dato |
| Derivado | Resultado calculado a partir de fuentes autoritativas | Se reconstruye desde sus dependencias |
| Dinámico | Estado que cambia durante la simulación | Su subsistema propietario controla las transiciones |
| Proyección de ejecución | Vista/snapshot preparada para un consumidor | Es descartable y debe poder invalidarse/reconstruirse |

No se declara que todo el personaje esté ya dentro de un agregado persistente. El repositorio todavía tiene fuentes autoritativas separadas, descritas a continuación.

## 3. Propiedad autoritativa actualmente registrada

El código implementa `CurrentDataOwnershipCatalog`, que construye un `DataOwnershipRegistry` inmutable. El registro rechaza cualquier clave declarada más de una vez, incluso si las dos declaraciones nombran al mismo dueño. Las claves desconocidas no adquieren un dueño implícito.

| Clave | Dueño actual | Alcance |
|---|---|---|
| `character.identity` | `PlayerCharacter` | Identidad estable del jugador |
| `character.class` | `PlayerCharacter` | Clase permanente |
| `character.attributes` | `PlayerCharacter` | Ocho atributos permanentes actuales |
| `character.lifecycle` | `PlayerCharacter` | Ciclo de vida activo/retirado |
| `combat.vitality` | `ICombatTemporalStateStore` | Vitalidad segmentada durante combate |
| `combat.posture` | `ICombatTemporalStateStore` | Postura durante combate |
| `combat.impact-debt` | `ICombatTemporalStateStore` | Deuda de Impacto y metadatos temporales asociados |
| `combat.logical-time` | `ICombatTemporalStateStore` | Checkpoint del reloj lógico de combate |
| `economy.souls` | `SoulWallet` | Saldo autoritativo de Almas y revisión |
| `player.energy` | `PlayerEnergyState` | Seis pools de energía, cantidades actuales, máximos, desbloqueos y revisión |

Este catálogo documenta y valida la unicidad de las declaraciones; no intercepta automáticamente todas las escrituras. Las rutas actuales de progresión validan también el propietario de PlayerEnergyState; PlayerEnergyStateService valida el propietario antes de cada transición runtime. Cada nuevo dominio debe conectar sus límites de escritura a sus comandos/repositorios, sin crear un gestor global que pueda mutar datos ajenos.

### Propiedad que permanece separada

- `CombatantDefinition` es una entrada de composición suministrada por el sistema propietario de personaje/contenido/encuentro.
- `DerivedStatisticsCalculator` es la autoridad matemática de las 54 estadísticas derivadas desde los ocho atributos.
- `CombatantRegistrationService` compone las estadísticas y recursos necesarios para combate.
- El almacén temporal de combate no pasa a ser dueño de atributos, clase, equipo, inventario ni progresión.
- `SoulWallet` es el propietario del saldo de Almas; `ISoulWalletRepository` persiste sus snapshots sin apropiarse de las reglas de ingreso o gasto.
- No se declara todavía un dueño implementado para equipo, inventario, habilidades, efectos, mundo o misiones; esos subsistemas no deben recibir propietarios ficticios antes de existir.

## 4. Dependencias de estadísticas derivadas

Se incorporó un grafo inmutable formado por reglas explícitas `DerivedDependencyRule`. Cada regla relaciona una salida derivada con las entradas de las que depende. El grafo construye un índice inverso y ofrece `GetAffectedOutputs`.

Cuando cambia una entrada:

1. Se identifica su nodo de dependencia.
2. Se buscan únicamente las salidas que dependen de ese nodo.
3. Cada salida afectada se trata como una entrada modificada para encontrar dependencias transitivas.
4. Se devuelve un conjunto único y ordenado de salidas afectadas.

El grafo no ejecuta fórmulas, no modifica snapshots y no altera el balance. Su responsabilidad es describir el alcance de la invalidación. `DerivedStatisticsCalculator.CalculateSelected` consume los prerrequisitos declarados y evalúa únicamente las salidas solicitadas más las salidas intermedias necesarias para sus fórmulas. `DerivedStatisticsProjectionCache` mantiene los valores no afectados y sustituye solo las proyecciones invalidadas.

### Integración con las 54 estadísticas

`DerivedStatisticsDependencyGraph.Create(snapshot)` obtiene las dependencias directas de las trazas reales de contribución de `DerivedStatisticsCalculator`. Así, la matriz de atributos no se duplica en una segunda tabla manual.

Las dependencias derivadas también se declaran para las fusiones de energía: `MaximumNaturalEnergy` depende de Aura y Maná; `MaximumAstralPower` depende de Maná y Prana; `MaximumAbyssalEnergy` depende de Prana y Aura. `JumpHeight` depende de `JumpSpeed`, porque el calculador obtiene la altura a partir de la velocidad de salto. Por ello, invalidar una entrada básica propaga la invalidación solo a las salidas que dependen de ella.

Los valores fijos sin contribuciones ni dependencias declaradas no se marcan como afectados por cambios de atributos.

## 5. Integración runtime de proyecciones

`DerivedStatisticsProjectionCache` mantiene un snapshot por entidad, sus atributos fuente, revisión y grafo de dependencias. Al cambiar uno o varios atributos, calcula el conjunto afectado, ejecuta `CalculateSelected` para ese conjunto y conserva los objetos de valor no afectados. Si los atributos no cambian, no recalcula ninguna salida ni avanza la revisión. `CombatantRegistrationService` utiliza el cache al componer perfiles nuevos y al rehidratar perfiles.

La caché es una proyección reconstruible, no una fuente autoritativa ni persistente. `CombatantRegistrationService.UpdateDefinition` permite actualizar una definición ya adjunta junto con un `CombatantResourceState` explícito: valida identificadores y máximos de las barras, construye el siguiente estado y lo confirma mediante `ICombatTemporalStateStore.TryCommit` con control de revisión. No rellena ni conserva automáticamente valores; el llamador debe proporcionar los valores actuales y los nuevos máximos. Así la transición queda atómica sin imponer una política de Vitalidad/Postura no aprobada.

## 6. Reglas de composición preservadas

- `DerivedStatisticsCalculator` sigue siendo la autoridad matemática de base.
- Las contribuciones Principal/Secundaria y su trazabilidad se conservan.
- La curva derivada no se mezcla con la curva ofensiva.
- `StatModifier` continúa siendo una descripción inmutable: no se inventan reglas de acumulación, prioridad, duración, expiración ni redondeo.
- Equipo y efectos temporales no se suman todavía a la composición de las 54 estadísticas.
- Los valores derivados no se convierten en datos autoritativos ni se guardan como sustituto de sus fuentes.

## 7. Consistencia y límites

La invalidación selectiva es una capacidad de planificación, no una transacción. No cambia la garantía actual de atomicidad por impacto ni convierte el outbox en entrega exactamente una vez.

Las operaciones que modifiquen varios dominios deben tener un coordinador de caso de uso con participantes y límites de commit explícitos. Ya existe una transacción de progresión para personaje, wallet, combate y, cuando existe, energías; PlayerEnergyStateService coordina transiciones energéticas por CAS; el impacto tiene su propia atomicidad por impacto. Otras operaciones multicomponente deberán añadir sus participantes concretos. No se debe introducir una transacción global para toda la simulación ni publicar eventos como sustituto de una escritura autoritativa.

## 8. Persistencia y restauración

El documento JSON compartido v8 conserva estado temporal de combate, personaje jugador, wallet de Almas y PlayerEnergyState. Sigue sin ser el guardado completo del mundo ni de los dominios todavía no implementados.

La arquitectura objetivo debe persistir las fuentes autoritativas y el estado dinámico propiedad de cada dominio, con esquema versionado y migraciones. Las proyecciones derivadas se reconstruyen después de restaurar las fuentes. La rehidratación de combate ya existente debe seguir adjuntando definiciones sin reinicializar Vitalidad, Postura, Deuda, revisión ni reloj.

El formato compartido evolucionó a v8 para incorporar PlayerEnergyState, conservando migraciones desde v1–v7; las proyecciones derivadas siguen reconstruyéndose desde sus fuentes autoritativas.

## 9. Modificadores

`StatModifierSet` conserva ajustes independientes de los ocho atributos permanentes. `DerivedStatisticsModifierComposer` los aplica en orden explícito y produce un snapshot modificado trazable. `CombatantDefinition` puede suministrar el conjunto; la caché sigue conteniendo exclusivamente estadísticas base. Las operaciones, límites deliberados y pruebas están en [independent-stat-modifiers-v1.md](independent-stat-modifiers-v1.md).

## 10. Propiedad de datos

`DataOwnershipGuard` comprueba los propietarios declarados por `CurrentDataOwnershipCatalog` en el servicio de registro/actualización de combatientes y en `PlayerEnergyStateService`. Las pruebas verifican la encapsulación de `PlayerCharacter`, `CombatTemporalState` y `CombatantDefinition`. El alcance y las limitaciones están en [data-ownership-enforcement-v1.md](data-ownership-enforcement-v1.md).

## 11. Contenido versionado

`JsonCombatantProfileCatalog` carga perfiles JSON v1 con identificadores de contenido, versión por perfil, rol, atributos y configuración explícita de recursos/defensa. Los perfiles no contienen identidad runtime ni estado dinámico. La implementación está descrita en [versioned-combatant-content-catalog-v1.md](versioned-combatant-content-catalog-v1.md).

## 12. Secuencia de implementación pendiente

1. **Propiedad y límites de escritura:** cubiertos para las rutas actuales de personaje, combate, Almas y energía; ampliar guardas y pruebas cuando se incorporen nuevos dominios.
2. **Actualización autoritativa de personajes:** implementada para personaje, débito de Almas, recursos de combate y energías cuando existe PlayerEnergyState, mediante `PurchaseAttributePoint` y compare-and-swap. La transición de cantidades/máximos sigue siendo explícita; no se infiere curación ni relleno.
3. **Modificadores:** componer equipo y efectos solo después de aprobar orden, acumulación, sustitución, exclusiones, duración y redondeo.
4. **Modelo integral del personaje:** coordinar atributos, progresión, recursos, equipo, inventario y habilidades sin transferir propiedad entre dominios.
5. **Persistencia integral:** contratos de guardado, esquemas versionados, migraciones, restauración y validación de integridad.
6. **Operaciones multicomponente:** progresión y commits de impacto ya tienen límites atómicos; extender el patrón a nuevas operaciones concretas con pruebas de fallo/recuperación.
7. **Contenido versionado:** catálogo JSON v1 de perfiles de combate implementado; extenderlo a nuevos tipos de contenido cuando sus modelos estén definidos.
8. **Integración general:** consumidores, host headless y documentación reconciliados.

## 13. Pruebas incorporadas

- Rechazo de dos reglas para una misma salida.
- Invalidación directa y transitiva, con resultado determinista.
- Terminación ante ciclos defensivos en la descripción del grafo.
- Construcción de las dependencias de estadísticas desde las contribuciones del calculador.
- Invalidación transitiva de altura al cambiar la velocidad de salto.
- Actualización de perfiles adjuntos con transición explícita de recursos, validación de capacidades y commit por revisión.
- Unicidad del catálogo de propiedad y ausencia de dueño implícito para claves desconocidas.

## 14. Criterio de cierre de esta primera entrega

Esta entrega establece las primitivas verificables de propiedad e invalidación. **No cierra por sí sola la arquitectura completa.** La aceptación global requiere completar las fases de escritura, composición runtime, persistencia, consistencia e integración descritas arriba y verificar que los criterios generales se cumplen con pruebas de extremo a extremo.
