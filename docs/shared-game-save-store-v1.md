# Almacén compartido de guardado — v1.0

**Estado:** `JsonCombatTemporalStateStore` implementa el primer documento de guardado compartido para personaje jugador y estado temporal de combate; PR #19 validada por CI .NET 8 (356/356 pruebas). No es todavía un guardado completo del mundo.

## 1. Composición

`HeadlessCombatRuntime` construye una sola instancia de `JsonCombatTemporalStateStore` y la utiliza mediante dos puertos:

- `ICombatTemporalStateStore` para recursos, Deuda de Impacto, reloj lógico, revisiones y outbox;
- `IPlayerCharacterRepository` para identidad, clase, baseline, atributos permanentes y ciclo de vida.

El runtime expone el segundo puerto como `PlayerCharacters`. Ambos dominios conservan sus propietarios y contratos; comparten el documento durable, no el modelo de dominio.

## 2. Esquema v6

El documento contiene:

- versión del esquema;
- tick lógico y tasa de ticks;
- combatientes y sus recursos/estadísticas temporales;
- IDs de impactos comprometidos y outbox pendiente;
- personajes jugadores con identidad, clase, ciclo de vida, baseline y atributos actuales.

Las colecciones se serializan en orden determinista. Los personajes se clonan al guardar y al cargar, por lo que el repositorio no expone una referencia mutable interna.

## 3. Migración

El cargador acepta los esquemas de combate v1, v2, v3, v4 y v5 existentes. Los documentos anteriores no contienen personajes y se interpretan con una colección de personajes vacía. La primera mutación posterior los escribe con el esquema v6 y el campo `PlayerCharacters`.

No se descartan los campos anteriores de reloj, estado, IDs comprometidos ni outbox. Las migraciones existentes de v1–v5 se conservan.

## 4. Atomicidad y concurrencia

Cada mutación escribe el documento completo a un archivo temporal del mismo directorio, fuerza el contenido al disco y reemplaza atómicamente el destino. Por tanto, una escritura de personaje no deja el archivo con el estado de combate truncado, y una escritura de combate conserva los personajes ya guardados.

La sincronización y compare-and-swap se limitan a una instancia del repositorio dentro de un proceso. Dos procesos o dos instancias independientes no comparten un bloqueo. La atomicidad de una mutación individual tampoco equivale todavía a una transacción de caso de uso que cambie simultáneamente el personaje y el combate.

## 5. Límites

El documento compartido no incluye todavía saldo de Almas, equipo, inventario, habilidades, energías runtime, heridas, efectos, compañeros, misiones, reputación, Nemesis ni mundo. Tampoco existe todavía un coordinador que comprometa en una sola operación el coste de progresión, el cambio de atributos y el nuevo estado de recursos.

El adaptador `JsonPlayerCharacterRepository` sigue disponible para contextos que quieran persistencia independiente por personaje. El host headless usa el almacén compartido.

## 6. Validación

- Personaje y combatiente sobreviven juntos a una reconstrucción del runtime.
- La rehidratación de combate no reinicializa recursos ni revisión.
- Las lecturas de personaje devuelven snapshots separados de la instancia interna.
- La migración v5 → v6 conserva el reloj y añade una colección de personajes vacía.
