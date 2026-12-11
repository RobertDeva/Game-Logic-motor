# Modificadores independientes de atributos — v1.0

**Estado:** modelo inmutable y composición de estadísticas derivadas integrados en la entrada de combate. No se han añadido modificadores de balance a perfiles reales.

## 1. Separación de fuentes

`CharacterAttributes` continúa siendo la fuente de atributos permanentes. `DerivedStatisticsCalculator` produce el snapshot base puro. `StatModifierSet` contiene ajustes separados procedentes de fuentes como equipo, efectos o contenido.

Los modificadores no escriben en `PlayerCharacter.Attributes` ni alteran el snapshot base. Se aplican después de recuperar el snapshot desde `DerivedStatisticsProjectionCache`; por tanto, un cambio de modificadores no fuerza a recalcular las fórmulas base de los ocho atributos.

## 2. Modelo

Cada `StatModifier` declara:

- ID estable del modificador;
- ID de su fuente;
- estadística derivada objetivo;
- operación;
- magnitud;
- orden explícito.

Operaciones disponibles:

| Operación | Resultado |
|---|---|
| `AddFlat` | valor actual + magnitud |
| `AddPercentage` | valor actual + (valor actual × magnitud) |
| `Multiply` | valor actual × magnitud |
| `Override` | magnitud como nuevo valor |

En `AddPercentage`, `0.10` representa +10 %. Las operaciones se ejecutan secuencialmente por orden ascendente; empates se resuelven por ID ordinal. El orden es parte del dato suministrado por el propietario de los modificadores.

## 3. Política deliberadamente explícita

No se introducen grupos de acumulación, límites máximos/mínimos, redondeo, prioridades implícitas, duración ni reglas de eliminación. El sistema propietario debe construir el conjunto de modificadores y su orden. Los efectos temporales futuros podrán retirar sus modificadores cuando expiren; el scheduler/efectos todavía no se implementa aquí.

No se cambian fórmulas de estadísticas base ni valores de balance.

## 4. Integración

`CombatantDefinition` acepta un `StatModifierSet` opcional. `CombatantRegistrationService`:

1. obtiene el snapshot base de la caché selectiva;
2. compone los modificadores explícitos;
3. proyecta el resultado a los contratos de consumidores;
4. construye los recursos con los máximos efectivos.

La rehidratación debe recibir la misma definición y conjunto de modificadores desde sus propietarios. Los modificadores no se duplican dentro del estado temporal de combate.

## 5. Trazabilidad y pruebas

Cada estadística modificada conserva el valor base, el valor final y la secuencia de aplicaciones con entrada/salida por modificador. Las pruebas cubren orden determinista, operaciones, valores no modificados, rechazo de IDs duplicados y la integración con máximos de recursos sin alterar atributos permanentes.
