# Transacción atómica de progresión, wallet y combate — v1.0

**Estado:** la transacción de progresión confirma personaje, wallet de Almas, estado de energías y estado de combate en una única escritura del documento compartido v8.

## 1. Propósito

Una operación de progresión puede cambiar simultáneamente:

- un punto de atributo permanente del `PlayerCharacter`;
- el débito correspondiente de la wallet de Almas;
- máximos derivados y estado actual de recursos del combatiente;
- contratos derivados que se consumen al resolver impactos.

No debe persistirse primero el personaje, después la wallet y finalmente el combate, porque una interrupción dejaría los tres dominios en versiones incompatibles.

## 2. Contrato de transacción

`IGameSaveTransactionStore.TryCommitPlayerProgression` recibe snapshots esperados y actualizados de personaje, wallet y combatiente, además de snapshots de energía cuando el jugador ya posee ese estado. En el runtime modular SAVE-01, `JsonPlayerSaveStateStore` proyecta personaje, wallet, energías y supervivencia Vitalidad/Postura en una única escritura atómica del snapshot `.sav` completo. La transición temporal del combatiente se aplica después al almacén en memoria, bajo el mismo gate del runtime; la comprobación previa del snapshot temporal y la exclusión de mutaciones concurrentes hacen que ese commit temporal sea determinista. Si existe un estado de energía persistido, omitirlo impide confirmar la progresión.

La operación valida el snapshot esperado del personaje por valor —identidad, clase, baseline inicial, atributos actuales y ciclo de vida—, no solo por ID. Esto evita que una instancia obsoleta del mismo personaje supere el control de concurrencia.

La operación valida:

1. una misma identidad para personaje, wallet y combatiente;
2. que clase, baseline inicial y ciclo de vida del personaje no cambien;
3. que el personaje aumente exactamente un nivel mediante un único punto de atributo;
4. que la wallet pertenezca al mismo jugador, reduzca el saldo y avance su revisión exactamente una vez;
5. que la revisión del estado de combate avance exactamente una vez;
6. que, cuando existe estado de energía, ambos snapshots pertenezcan al mismo jugador, la revisión avance exactamente una vez y los seis máximos coincidan con el contrato de recursos actualizado;
7. que los snapshots esperados de todos los participantes sigan siendo los almacenados.

Si cualquiera de los snapshots participantes está obsoleto, devuelve `false` y no persiste ninguno de los cambios.

## 3. Coordinación de aplicación

`CombatantRegistrationService.PurchaseAttributePoint`:

- valida que la definición corresponda al jugador actualizado;
- valida que la wallet pertenezca al jugador y calcula el débito inmutable mediante ProgressionCostCalculator a partir del nivel objetivo;
- rechaza saldo insuficiente antes de intentar el commit;
- recalcula solo las estadísticas afectadas mediante la caché selectiva;
- exige que el llamador suministre el nuevo `CombatantResourceState` con identificadores y máximos compatibles;
- conserva Deuda de Impacto y tiempo lógico;
- crea la siguiente revisión;
- cuando existe estado de energía, exige snapshots esperados y actualizados explícitos; el llamador conserva las cantidades actuales de los seis pools y usa `PlayerEnergyState.TryReconfigure` para aplicar los nuevos máximos derivados;
- exige que no haya un combate activo y que `IPlayerSaveSafetyAuthority.EvaluateRestSave()` autorice la operación; la progresión de este contrato ocurre en un límite seguro de descanso, no durante un encuentro;
- compromete personaje, wallet, energías y la proyección de supervivencia mediante el puerto transaccional;
- actualiza el estado temporal en memoria solo después del commit durable exitoso. El runtime modular serializa ambas fases bajo un gate compartido y comprueba previamente el snapshot esperado.

`HeadlessCombatRuntime.PurchaseAttributePoint` expone este caso de uso.

## 4. Política de recursos

No se decide automáticamente si una subida de atributo rellena Vitalidad, conserva el valor absoluto o conserva un porcentaje. El llamador debe construir explícitamente el estado de recursos resultante. La transacción valida su compatibilidad y lo persiste junto con el personaje.

No se permite cambiar clase, baseline, ciclo de vida ni política de Deuda mediante esta operación.

## 5. Límites

La política de coste se mantiene en ProgressionCostCalculator, independiente del coordinador transaccional. Aplica el 90 % del coste original por nivel, con redondeo al entero más cercano; la curva original se conserva para trazabilidad. Tampoco incluye inventario, equipo, habilidades ni otros dominios.

La implementación durable sigue siendo single-process/single-instance. La coordinación entre procesos requiere un mecanismo de almacenamiento con compare-and-swap distribuido. Los personajes antiguos sin estado de energía conservan la ruta compatible; cuando el estado existe, la energía es participante obligatorio.

## 6. Pruebas

- Commit exitoso de un punto de atributo, débito de Almas, energías y supervivencia player-owned en un único snapshot durable `.sav`; la transición temporal del combatiente se aplica bajo el mismo gate del runtime.
- Rechazo por saldo insuficiente sin mutar ninguno de los tres dominios.
- Rechazo de una wallet obsoleta sin commit parcial.
- Persistencia y restauración de los tres dominios.
- Rechazo de reintento con snapshot obsoleto.
- Ausencia de commit parcial cuando el personaje ya cambió.
