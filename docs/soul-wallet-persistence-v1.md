# Persistencia de la wallet de Almas — v1.0

**Estado:** agregado de dominio inmutable, repositorio, transacciones de progresión y persistencia en el snapshot modular `.sav` implementados. La ruta SQLite heredada permanece disponible por compatibilidad.

## 1. Propiedad

La wallet de Almas pertenece al jugador identificado por EntityId. SoulWallet es propietario del saldo y de su revisión. El repositorio persiste snapshots y no decide recompensas, costes ni fuentes de ingreso.

## 2. Modelo

SoulWallet conserva PlayerId, Balance y Revision. El saldo y la revisión son valores no negativos representados como Int64. TryDebit y TryCredit producen una nueva instancia y nunca mutan el snapshot anterior. Ambos rechazan cantidades no positivas. El débito falla si el saldo es insuficiente; el crédito falla si desbordaría Int64. No se introduce un límite máximo artificial para el saldo.

## 3. Persistencia

`JsonPlayerSaveStateStore` conserva wallets en el snapshot `.sav` junto con personajes, energías y supervivencia Vitalidad/Postura. Cada slot es un snapshot completo con commit atómico y compare-and-swap por revisión. El estado temporal restante del encuentro no se incluye en el archivo y se descarta al reiniciar. La ruta SQLite histórica sigue disponible solo como compatibilidad.

La importación de JSON heredado conserva el archivo original y solo crea el slot después de validar el documento. Los catálogos authored/static permanecen JSON y no forman parte del guardado.

La wallet es inmutable; las consultas no exponen una referencia mutable interna.

## 4. Transacciones y límites

PurchaseAttributePoint coordina el débito con el incremento de atributos y el estado de combate en un commit durable; cuando PlayerEnergyState ya existe, su snapshot esperado también es obligatorio y se confirma con los demás participantes.

La wallet no define por sí sola una tabla completa de recompensas por enemigos, jefes, comercio, servicios o exploración. Tampoco define borrado en cascada entre wallet, personaje y estado de combate. No se modifican las curvas de progresión ni se inventan tasas de ingreso.

La persistencia no equivale a guardado completo del personaje/mundo. Equipo, inventario, habilidades, efectos, compañeros, misiones, reputación, Nemesis y estado espacial siguen fuera del agregado actual.

## 5. Concurrencia

El compare-and-swap utiliza snapshots/revisiones de slot. Una instancia obsoleta recibe conflicto explícito y debe reabrir el slot; no se realiza merge automático de estado autoritativo. No es sincronización cloud ni resolución de conflictos entre dispositivos.

## 6. Pruebas

Las pruebas cubren round-trip, orden determinista, snapshots obsoletos, transacciones de progresión y migración explícita desde fuentes JSON/SQLite heredadas al formato modular `.sav`.
