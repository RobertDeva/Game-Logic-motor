# Almacén compartido de guardado — v1.0

**Estado:** `JsonCombatTemporalStateStore` implementa el documento de guardado compartido v8, con personaje, wallet, estado runtime de energías y combate. La transacción de progresión incluye PlayerEnergyState cuando existe un estado persistido; valida su revisión y sus máximos derivados. No es todavía un guardado completo del mundo.

## 1. Composición

`HeadlessCombatRuntime` construye una sola instancia de `JsonCombatTemporalStateStore` y la utiliza mediante dos puertos:

- `ICombatTemporalStateStore` para recursos, Deuda de Impacto, reloj lógico, revisiones y outbox;
- `IPlayerCharacterRepository` para identidad, clase, baseline, atributos permanentes y ciclo de vida;
- `ISoulWalletRepository` para el saldo y la revisión de la wallet de Almas;
- `IPlayerEnergyStateRepository` para las seis energías, sus cantidades actuales, máximos, desbloqueos y revisión.

El runtime expone los puertos como `PlayerCharacters`, `SoulWallets` y `PlayerEnergies`, y ofrece `PlayerEnergyStateService` como límite de mutación runtime. Cada dominio conserva sus propietarios y contratos; comparten el documento durable, no el modelo de dominio.

## 2. Esquema v8

El documento contiene:

- versión del esquema;
- tick lógico y tasa de ticks;
- combatientes y sus recursos/estadísticas temporales;
- IDs de impactos comprometidos y outbox pendiente;
- personajes jugadores con identidad, clase, ciclo de vida, baseline y atributos actuales;
- wallets de Almas por jugador, con saldo Int64 y revisión;
- PlayerEnergyStates por jugador, con seis pools, cantidades actuales, máximos, flags de desbloqueo y revisión.

Las colecciones se serializan en orden determinista. Los personajes se clonan al guardar y al cargar, por lo que el repositorio no expone una referencia mutable interna.

## 3. Migración

El cargador acepta los esquemas v1 a v7 existentes. Los documentos v1–v5 se interpretan sin personajes, wallets ni estado de energías; los documentos v6 conservan personajes; los documentos v7 conservan personajes y wallets. Los documentos anteriores a v8 se interpretan con una colección de PlayerEnergyStates vacía. La primera mutación posterior los escribe con el esquema v8.

No se descartan los campos anteriores de reloj, estado, IDs comprometidos, outbox ni personajes. Las migraciones existentes de v1–v6 se conservan.

## 4. Atomicidad y concurrencia

Cada mutación escribe el documento completo a un archivo temporal del mismo directorio, fuerza el contenido al disco y reemplaza atómicamente el destino. Por tanto, una escritura de personaje no deja el archivo con el estado de combate truncado, y una escritura de combate conserva los personajes ya guardados.

La sincronización y compare-and-swap se limitan a una instancia del repositorio dentro de un proceso. Dos procesos o dos instancias independientes no comparten un bloqueo. La operación `IGameSaveTransactionStore.TryCommitPlayerProgression` compromete personaje, débito de wallet y estado temporal de combate; si existe PlayerEnergyState, exige y confirma también su snapshot actualizado en la misma escritura.

## 5. Límites

El documento compartido ya incluye personaje, saldo y revisión de Almas, seis pools de energía y estado temporal de combate. Todavía no incluye equipo, inventario, habilidades, heridas, efectos, compañeros, misiones, reputación, Nemesis ni mundo. La transacción de progresión confirma en una operación el punto de atributo comprado, el débito de Almas, los recursos de combate y, cuando existe, los seis pools de energía y sus desbloqueos.

El adaptador `JsonPlayerCharacterRepository` sigue disponible para contextos que quieran persistencia independiente por personaje. El host headless usa el almacén compartido.

## 6. Validación

- Personaje, wallet y combatiente sobreviven juntos a una reconstrucción del runtime.
- La rehidratación de combate no reinicializa recursos ni revisión.
- Las lecturas de personaje devuelven snapshots separados de la instancia interna.
- La migración v5 → v7 conserva reloj y estado y añade colecciones vacías de personajes/wallets;
- La migración v6 → v7 conserva los personajes existentes y añade una colección vacía de wallets;
- Las wallets sobreviven a la reconstrucción del runtime y se cargan en orden determinista;
- Una compra de atributo calcula el coste desde el nivel general objetivo y persiste el débito de Almas junto con personaje y combate;
- Cuando existe PlayerEnergyState, la compra exige su snapshot esperado, conserva las cantidades actuales explícitas, valida los nuevos máximos derivados y confirma el estado de energía junto con los demás participantes; las mutaciones ordinarias usan `TryUpdateEnergyState` con compare-and-swap y el guardado inicial no puede sobrescribir un estado existente;
- PlayerEnergyState sobrevive a la reconstrucción del runtime sin reinicializar cantidades ni desbloqueos.
