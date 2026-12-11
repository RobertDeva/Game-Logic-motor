# Transacción atómica de personaje y combate — v1.0

**Estado:** implementada en `IGameSaveTransactionStore` y validada mediante CI .NET 8 (357/357 pruebas).

## 1. Propósito

Una operación de progresión puede cambiar simultáneamente:

- atributos permanentes del `PlayerCharacter`;
- máximos derivados y estado actual de recursos del combatiente;
- contratos derivados que se consumen al resolver impactos.

No debe persistirse primero el personaje y después el combate, porque una interrupción dejaría ambos dominios en versiones incompatibles.

## 2. Contrato de transacción

`IGameSaveTransactionStore.TryCommitPlayerCharacterAndCombatant` recibe snapshots esperados y actualizados de ambos dominios. `JsonCombatTemporalStateStore` implementa la operación con una única escritura atómica del documento v7.

La operación valida:

1. una misma identidad para personaje y combatiente;
2. que clase, baseline inicial y ciclo de vida del personaje no cambien;
3. que ningún atributo permanente disminuya;
4. que la revisión del estado de combate avance exactamente una vez;
5. que el snapshot esperado del personaje siga siendo el almacenado;
6. que la revisión de combate esperada siga vigente.

Si cualquiera de los dos snapshots está obsoleto, devuelve `false` y no persiste ninguno de los cambios.

## 3. Coordinación de aplicación

`CombatantRegistrationService.UpdatePlayerAndCombatant`:

- valida que la definición corresponda al jugador actualizado;
- recalcula solo las estadísticas afectadas mediante la caché selectiva;
- exige que el llamador suministre el nuevo `CombatantResourceState` con identificadores y máximos compatibles;
- conserva Deuda de Impacto y tiempo lógico;
- crea la siguiente revisión;
- compromete personaje y combate mediante el puerto transaccional;
- actualiza la composición en memoria solo después del commit exitoso.

`HeadlessCombatRuntime.UpdatePlayerAndCombatant` expone este caso de uso.

## 4. Política de recursos

No se decide automáticamente si una subida de atributo rellena Vitalidad, conserva el valor absoluto o conserva un porcentaje. El llamador debe construir explícitamente el estado de recursos resultante. La transacción valida su compatibilidad y lo persiste junto con el personaje.

No se permite cambiar clase, baseline, ciclo de vida ni política de Deuda mediante esta operación.

## 5. Límites

La wallet de Almas ya se persiste en el documento compartido v7, pero su débito todavía no participa en esta transacción. Tampoco se incluyen inventario, equipo, habilidades ni otros dominios. Cuando exista el dominio de progresión económica, su saldo y gasto deberán incorporarse al mismo límite transaccional para que un nivel no pueda concederse sin cobrar su coste ni cobrarse sin concederlo.

La implementación durable sigue siendo single-process/single-instance. La coordinación entre procesos requiere un mecanismo de almacenamiento con compare-and-swap distribuido.

## 6. Pruebas

- Commit exitoso de atributos y recursos en una sola operación.
- Persistencia y restauración de ambos dominios.
- Rechazo de reintento con snapshot obsoleto.
- Ausencia de commit parcial cuando el personaje ya cambió.
