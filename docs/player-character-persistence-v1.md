# Persistencia del personaje jugador — v1.0

**Proyecto:** Mythical Exodus  
**Estado:** persistencia autoritativa de los campos existentes de `PlayerCharacter` implementada en PR #18; CI .NET 8 satisfactoria (353/353 pruebas). No representa todavía un guardado integral de partida.

## 1. Propiedad

`PlayerCharacter` sigue siendo el dueño de la identidad, clase, baseline inicial de atributos, atributos permanentes actuales y ciclo de vida. `IPlayerCharacterRepository` es un puerto de persistencia; `JsonPlayerCharacterRepository` serializa y restaura esos datos sin convertirse en su autoridad de dominio.

## 2. Datos persistidos

Cada documento contiene:

- versión de esquema;
- identidad estable (`EntityId`);
- clase permanente;
- indicador de ciclo de vida activo/retirado;
- ocho atributos iniciales del personaje;
- ocho atributos permanentes actuales.

El baseline inicial se guarda como dato histórico. Al restaurar, no se vuelve a calcular a partir de `PlayerClassDefaults`: así una modificación futura de los valores iniciales de clase no cambia el nivel de un personaje ya creado.

El nivel continúa derivándose de la diferencia entre atributos actuales e iniciales; no se persiste como una segunda fuente de verdad.

## 3. Formato y atomicidad

- El adaptador independiente `JsonPlayerCharacterRepository` usa un archivo JSON por identidad: `player-{EntityId}.json`. El host headless utiliza `JsonCombatTemporalStateStore` como implementación compartida de ambos puertos; el documento combinado v6 está descrito en [shared-game-save-store-v1.md](shared-game-save-store-v1.md).
- Esquema del adaptador independiente: v1. Esquema del documento compartido usado por el host headless: v6.
- Enumeraciones serializadas como texto; no se aceptan valores numéricos de enumeración.
- La escritura usa un archivo temporal en el mismo directorio y reemplazo atómico del destino.
- `LoadAll` devuelve personajes en orden determinista de identidad.
- `Load` devuelve `null` si el archivo no existe; documentos corruptos, versiones desconocidas o invariantes inválidas producen `InvalidDataException`.
- La implementación serializa operaciones dentro de un proceso. No ofrece bloqueo entre procesos o instancias independientes.

No existía un formato previo de guardado del personaje que requiriera migración. La versión queda explícita para que una evolución futura incorpore migradores antes de sustituir el esquema activo; no se declara una migración inexistente.

## 4. Restauración e invariantes

La rehidratación usa `PlayerCharacter.Restore`, que:

1. conserva la identidad y clase;
2. restaura el baseline original;
3. restaura atributos actuales y valida que ninguno sea inferior al baseline;
4. restaura el estado activo/retirado;
5. deja que `Level` se derive de los atributos restaurados.

La restauración no reinicializa recursos de combate ni altera el almacén temporal. Esos datos siguen perteneciendo a `ICombatTemporalStateStore` y su adaptador JSON.

## 5. Límites actuales

Esta entrega persiste únicamente los campos que ya existen en `PlayerCharacter`. No incluye todavía:

- saldo y transacciones de Almas;
- progresión de habilidades y puntos de Artes;
- equipo, inventario y cargas equipadas;
- reservas de Aura, Maná, Prana y energías superiores;
- heridas, efectos temporales y estados fuera del combate;
- compañeros, misiones, reputación, Nemesis y mundo;
- transacción atómica del coste de Almas y de otros dominios de progresión. El almacén compartido ya compromete atributos permanentes y estado de combate juntos mediante `IGameSaveTransactionStore`.

Por tanto, no debe presentarse como guardado completo del personaje ni del mundo. La siguiente fase debe incorporar los dominios existentes mediante sus propios snapshots y un coordinador de guardado, sin transferir propiedad ni duplicar datos derivados.

## 6. Pruebas

- Round-trip de identidad, clase, baseline, atributos actuales, nivel y ciclo de vida.
- Reemplazo de una partida ya guardada.
- Orden determinista de `LoadAll`.
- Rechazo de versiones desconocidas e invariantes de atributos inválidas.
- Eliminación aislada de un registro.
- Limpieza del archivo temporal después de la escritura.
