# Almacén compartido de guardado — v1.0 (ruta legacy)

> **Estado actualizado (17 de diciembre de 2026):** este documento describe el agregado histórico `JsonCombatTemporalStateStore` / `SqliteCombatTemporalStateStore`. No es el contrato del runtime modular SAVE-01 integrado en main. La ruta modular utiliza `.sav` JSON por slot y mantiene el estado temporal del encuentro en memoria.

## Decisión

El documento versionado compartido conserva los dominios que históricamente participaron en la misma transacción legacy. En esa ruta, SQLite puede almacenar múltiples slots con el documento versionado completo como payload JSON. El runtime modular SAVE-01 no utiliza este agregado: escribe snapshots player-owned `.sav` por slot mediante `JsonFileSaveTransactionStore`.

El documento contiene estado de combate temporal, personajes, wallets de Almas, estados de energía, IDs de impactos comprometidos y outbox. No es todavía un guardado integral del mundo.

**Advertencia de alcance:** las secciones siguientes describen el diseño legacy para mantener compatibilidad y facilitar importación. No deben interpretarse como el formato del snapshot modular. La separación SAVE-01 está implementada en la composición modular integrada en main, pero el mundo persistente y el cutover por instalación siguen pendientes.

## 1. Puertos y propiedad

El runtime comparte el mismo agregado durable a través de puertos distintos:
- ICombatTemporalStateStore para recursos, Deuda de Impacto, reloj lógico, revisiones y outbox;
- IPlayerCharacterRepository para identidad, clase, baseline, atributos y ciclo de vida;
- ISoulWalletRepository para saldo y revisión de wallet;
- IPlayerEnergyStateRepository para seis energías, cantidades, máximos, desbloqueos y revisión.

Cada dominio conserva sus propietarios y contratos. Comparten el documento durable, no el modelo de dominio.

## 2. Payload versionado

El payload conserva:
- versión de esquema;
- tick lógico y tasa de ticks;
- combatientes y recursos/estadísticas temporales;
- IDs de impactos comprometidos y outbox pendiente;
- personajes jugadores con identidad, clase, ciclo de vida, baseline y atributos;
- wallets de Almas por jugador;
- PlayerEnergyStates con seis pools, cantidades, máximos, desbloqueos y revisión.

Las colecciones se serializan en orden determinista. Los snapshots de personaje se separan de las instancias internas para evitar exponer referencias mutables.

## 3. SQLite y slots

La infraestructura crea GameSaveSlots con:
- SlotId: identificador estable y clave primaria;
- PayloadJson: documento de guardado versionado completo;
- Revision: revisión monotónica del slot;
- UpdatedAtUtc: instante UTC de la última escritura.

Cada mutación serializa el documento completo y lo confirma en una transacción SQLite. Las escrituras usan compare-and-swap por revisión. Si otra instancia modificó el slot desde que se abrió, el escritor obsoleto recibe conflicto explícito y debe reabrir el slot; no se intenta fusionar estado autoritativo.

Se habilitan WAL, foreign keys y busy timeout acotado. Se conserva el límite de agregado/serialización existente, en lugar de dividir el estado autoritativo en tablas independientes.

## 4. Importación JSON heredada

Cuando el slot SQLite seleccionado todavía no existe y se proporciona una ruta JSON heredada:
1. el archivo original se lee sin modificarlo;
2. el loader versionado valida/restaura esquemas soportados 1–8;
3. solo después de validar se inserta el payload en una transacción SQLite;
4. el archivo original se conserva como respaldo;
5. las escrituras posteriores se dirigen a SQLite.

Un slot ya existente nunca se sobrescribe desde un JSON legado. Un documento inválido no crea un slot parcialmente importado.

El constructor JSON de HeadlessCombatRuntime permanece disponible por compatibilidad y pruebas heredadas. SQLite se selecciona explícitamente mediante database path y slot ID.

## 5. Límites

No incluye todavía equipo, inventario, habilidades, heridas, efectos, compañeros, misiones, reputación, Nemesis ni mundo completo. El estado espacial runtime tampoco está incluido en el payload actual.

La primera versión no implementa listado, borrado, duplicación de slots, cloud sync, sincronización entre dispositivos ni resolución automática de conflictos. El compare-and-swap detecta escritores obsoletos; no hace merge.

## 6. SAVE-01 — transición histórica (superada por la ruta modular)

SAVE-01 establece que no se puede guardar un estado recuperable por el jugador durante un combate. El guardado solo se habilita cuando el combate ha terminado y el jugador se encuentra en un estado seguro. Si el juego se interrumpe durante un combate, el siguiente inicio debe recuperar el último guardado seguro.

La implementación descrita en este documento todavía mezcla en el mismo documento durable el estado de combate y el estado de partida. Además, HeadlessCombatRuntime restaura su checkpoint operativo al arrancar. Por tanto, el agregado actual no puede tratarse todavía como el contrato final de guardado seguro del jugador.

La solución debe separar:
- **Guardado seguro del jugador:** snapshot recuperable que solo se actualiza después de terminar el combate y alcanzar un estado seguro.
- **Persistencia operativa de combate:** estado interno requerido por consistencia, transacciones, idempotencia y recuperación técnica. No debe ofrecer una opción de continuar la partida desde mitad del combate.
- **Checkpoint diagnóstico/de simulación:** snapshot interno opcional para pruebas o diagnóstico, sin autoridad para reemplazar el último guardado seguro.

No basta con bloquear el método que escribe el checkpoint: también se deben separar o coordinar los cambios de estado temporal, reloj, outbox de impactos y progreso persistido para que una interrupción no convierta un estado de combate en el último guardado recuperable.

La implementación debe incorporar un guard de guardado en la capa de aplicación/persistencia, un snapshot seguro independiente, una ruta de restauración que cargue exclusivamente ese snapshot al iniciar una partida y pruebas que cubran intentos de guardado durante combate, guardado en estado seguro e interrupción/reinicio durante combate.

**Estado:** texto histórico conservado para explicar por qué se separó el agregado. La implementación modular posterior se describe en `save-01-modular-runtime-migration-v1.md` y `save-01-host-lifecycle-contract-v1.md`; no utilizar esta sección como estado vigente.

## 7. Validación

Las pruebas de persistencia cubren reconstrucción de runtime, slots, transacciones, control de revisión y migración desde JSON legado. Esto no demuestra guardado integral del mundo, sincronización distribuida ni cumplimiento de SAVE-01.
