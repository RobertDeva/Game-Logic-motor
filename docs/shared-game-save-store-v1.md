# Almacén compartido de guardado — v1.0

## Decisión

El documento versionado compartido conserva los dominios que deben participar en una misma transacción de partida. El backend durable activo es SQLite con múltiples slots; cada slot contiene el documento versionado completo como payload JSON. El serializer y las migraciones existentes se reutilizan, sin convertir JSON authored/static en datos de guardado.

El documento contiene estado de combate temporal, personajes, wallets de Almas, estados de energía, IDs de impactos comprometidos y outbox. No es todavía un guardado integral del mundo.

**Advertencia de alcance:** este documento describe el agregado durable actual de la implementación. No demuestra que exista una separación entre el último guardado seguro del jugador y el estado operativo de combate. Esa separación es obligatoria para cumplir SAVE-01 y sigue pendiente.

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

## 6. SAVE-01 — separación pendiente del guardado seguro

SAVE-01 establece que no se puede guardar un estado recuperable por el jugador durante un combate. El guardado solo se habilita cuando el combate ha terminado y el jugador se encuentra en un estado seguro. Si el juego se interrumpe durante un combate, el siguiente inicio debe recuperar el último guardado seguro.

La implementación descrita en este documento todavía mezcla en el mismo documento durable el estado de combate y el estado de partida. Además, HeadlessCombatRuntime restaura su checkpoint operativo al arrancar. Por tanto, el agregado actual no puede tratarse todavía como el contrato final de guardado seguro del jugador.

La solución debe separar:
- **Guardado seguro del jugador:** snapshot recuperable que solo se actualiza después de terminar el combate y alcanzar un estado seguro.
- **Persistencia operativa de combate:** estado interno requerido por consistencia, transacciones, idempotencia y recuperación técnica. No debe ofrecer una opción de continuar la partida desde mitad del combate.
- **Checkpoint diagnóstico/de simulación:** snapshot interno opcional para pruebas o diagnóstico, sin autoridad para reemplazar el último guardado seguro.

No basta con bloquear el método que escribe el checkpoint: también se deben separar o coordinar los cambios de estado temporal, reloj, outbox de impactos y progreso persistido para que una interrupción no convierta un estado de combate en el último guardado recuperable.

La implementación debe incorporar un guard de guardado en la capa de aplicación/persistencia, un snapshot seguro independiente, una ruta de restauración que cargue exclusivamente ese snapshot al iniciar una partida y pruebas que cubran intentos de guardado durante combate, guardado en estado seguro e interrupción/reinicio durante combate.

**Estado:** decisión de diseño registrada; implementación SAVE-01 pendiente. No declarar el sistema de guardado terminado hasta que la separación y las pruebas anteriores estén implementadas.

## 7. Validación

Las pruebas de persistencia cubren reconstrucción de runtime, slots, transacciones, control de revisión y migración desde JSON legado. Esto no demuestra guardado integral del mundo, sincronización distribuida ni cumplimiento de SAVE-01.
