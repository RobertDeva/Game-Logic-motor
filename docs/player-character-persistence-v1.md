# Persistencia del personaje jugador — v1.0

**Proyecto:** Mythical Exodus  
**Estado:** los campos autoritativos existentes de PlayerCharacter tienen persistencia implementada. El host headless puede conservarlos en el documento de guardado por slot SQLite. No representa todavía un guardado integral del personaje o del mundo.

## 1. Propiedad

PlayerCharacter es propietario de identidad, clase, baseline inicial de atributos, atributos permanentes actuales y ciclo de vida. IPlayerCharacterRepository es un puerto de persistencia; los adaptadores serializan/restauran snapshots sin convertirse en autoridad de dominio.

## 2. Datos persistidos

Cada registro contiene:
- identidad estable (EntityId);
- clase permanente;
- indicador de ciclo de vida activo/retirado;
- ocho atributos iniciales;
- ocho atributos permanentes actuales.

El baseline inicial se conserva como dato histórico y no se recalcula desde PlayerClassDefaults al restaurar. El nivel se deriva de la diferencia entre atributos actuales e iniciales; no se persiste como una segunda fuente de verdad.

## 3. Adaptadores y formato

Hay dos adaptadores con responsabilidades distintas:

- JsonPlayerCharacterRepository es un adaptador independiente por personaje y conserva su propio documento/esquema JSON.
- El host headless utiliza el almacén compartido del runtime para persistir personaje, estado temporal de combate, wallet y energías.

El almacenamiento durable de partidas utiliza SQLite con database path y slot ID. Cada slot conserva el documento versionado completo como payload JSON interno, con transacciones y compare-and-swap por revisión. El documento compartido conserva su evolución de esquema y migraciones históricas. La importación desde un archivo JSON legado se realiza al crear un slot que todavía no existe; el archivo legado se conserva y no se elimina automáticamente.

No confundir el esquema del adaptador independiente por personaje con la versión del payload compartido de partida.

## 4. Restauración e invariantes

La rehidratación:
1. conserva identidad y clase;
2. restaura el baseline original;
3. restaura atributos actuales y valida que ninguno sea inferior al baseline;
4. restaura estado activo/retirado;
5. deja que Level se derive de los atributos restaurados.

La restauración del personaje no reinicializa recursos temporales de combate. El host adjunta la definición del combatiente al estado temporal ya restaurado.

## 5. Transacciones y límites

La transacción de progresión puede confirmar atributos, débito de Almas y estado temporal de combate en una operación. Cuando existe PlayerEnergyState persistido, también exige su snapshot esperado y confirma su actualización en la misma operación.

El guardado actual no incluye todos los dominios del personaje: equipo, inventario, progresión de habilidades, heridas, efectos, compañeros, misiones, reputación y mundo siguen fuera del agregado persistido. El estado espacial runtime tampoco está incluido todavía.

SQLite ofrece slots, transacciones y control de revisión; no implementa cloud sync, conflicto entre dispositivos, listado/copia/borrado de slots en esta versión ni merge automático entre instancias obsoletas.

## 6. Pruebas

La suite de persistencia cubre round-trip, baseline, atributos, nivel derivado, ciclo de vida, orden determinista, validación de snapshots, migraciones y reconstrucción de runtime. Las pruebas de SQLite cubren slots, commits, control de revisión e importación de JSON legado. No inferir de ello guardado integral del mundo.
