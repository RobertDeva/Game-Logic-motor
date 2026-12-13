# Persistencia de la wallet de Almas — v1.0

**Estado:** agregado de dominio inmutable, repositorio y persistencia JSON compartida v8 implementados.

## 1. Propiedad

La wallet de Almas pertenece al jugador identificado por EntityId. SoulWallet es el propietario del saldo y de su revisión. El repositorio persiste snapshots y no decide recompensas, costes ni fuentes de ingreso.

## 2. Modelo

SoulWallet conserva PlayerId, Balance y Revision. El saldo y la revisión son valores no negativos representados como Int64. TryDebit y TryCredit producen una nueva instancia y nunca mutan el snapshot anterior. Ambos rechazan cantidades no positivas. El débito falla si el saldo es insuficiente; el crédito falla si desbordaría Int64. No se introduce un límite máximo artificial para el saldo.

## 3. Persistencia

JsonCombatTemporalStateStore implementa ISoulWalletRepository como parte del documento compartido. El esquema pasa de v7 a v8 e incorpora PlayerEnergyStates, conservando SoulWallets, ordenadas de forma determinista por PlayerId.

Los esquemas históricos anteriores que no contenían wallets se aceptan mediante las migraciones existentes y restauran la colección correspondiente vacía cuando procede. La versión activa del documento compartido es v8; las escrituras posteriores conservan las colecciones y estados ya soportados por ese esquema.

La wallet es inmutable; las consultas no exponen una referencia mutable interna. La escritura conserva la atomicidad de reemplazo del documento compartido.

## 4. Límites deliberados

Esta entrega no implementa fórmula o tabla de coste de nivel, recompensas por enemigos/jefes/comercio/servicios/exploración  Tampoco define borrado en cascada entre wallet, personaje y estado de combate.

No se modifica ninguna curva de progresión ni se inventa una tasa de ingresos. La transacción `PurchaseAttributePoint` ya coordina el débito con el incremento de atributos y el estado de combate en un único commit durable. El coste lo obtiene de `ProgressionCostCalculator`, cuya política aprobada aplica el 90 % del coste original por nivel.
