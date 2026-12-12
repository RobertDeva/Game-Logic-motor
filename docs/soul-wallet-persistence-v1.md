# Persistencia de la wallet de Almas — v1.0

**Estado:** agregado de dominio inmutable, repositorio y persistencia JSON v8 implementados.

## 1. Propiedad

La wallet de Almas pertenece al jugador identificado por EntityId. SoulWallet es el propietario del saldo y de su revisión. El repositorio persiste snapshots y no decide recompensas, costes ni fuentes de ingreso.

## 2. Modelo

SoulWallet conserva PlayerId, Balance y Revision. El saldo y la revisión son valores no negativos representados como Int64. TryDebit y TryCredit producen una nueva instancia y nunca mutan el snapshot anterior. Ambos rechazan cantidades no positivas. El débito falla si el saldo es insuficiente; el crédito falla si desbordaría Int64. No se introduce un límite máximo artificial para el saldo.

## 3. Persistencia

JsonCombatTemporalStateStore implementa ISoulWalletRepository como parte del documento compartido. El esquema compartido activo es **v8** e incorpora PlayerEnergyStates, conservando SoulWallets ordenadas de forma determinista por PlayerId.

Los documentos anteriores a v7 no contenían wallets y se restauran con una colección vacía. El esquema v7 ya contenía personajes y wallets; la migración v7 → v8 conserva esas colecciones e incorpora PlayerEnergyStates vacío. La primera mutación posterior escribe el documento en v8.

La wallet es inmutable; las consultas no exponen una referencia mutable interna. La escritura conserva la atomicidad de reemplazo del documento compartido.

## 4. Límites deliberados

Esta entrega no implementa por sí sola una tabla completa de recompensas por enemigos, jefes, comercio, servicios o exploración. Tampoco define borrado en cascada entre wallet, personaje y estado de combate.

No se modifica ninguna curva de progresión ni se inventa una tasa de ingresos. La transacción PurchaseAttributePoint coordina el débito con el incremento de atributos y el estado de combate en un único commit durable; cuando el jugador ya tiene PlayerEnergyState persistido, ese estado también es participante obligatorio. El coste lo obtiene de ProgressionCostCalculator, cuya política aprobada aplica el 90 % del coste original por nivel.

## 5. Concurrencia

El compare-and-swap se realiza mediante snapshots esperados y revisiones dentro de una instancia del almacén. La implementación JSON actual no coordina escrituras concurrentes de varias instancias o procesos.

## 6. Pruebas

Las pruebas verifican round-trip, orden determinista, rechazo de snapshots obsoletos y persistencia conjunta de wallet, personaje y combate mediante la transacción de progresión. La compatibilidad del documento compartido v8 también cubre la migración desde esquemas anteriores.
