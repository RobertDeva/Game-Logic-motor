# Persistencia del personaje jugador — v1.0

**Proyecto:** Mythical Exodus  
**Estado:** persistencia autoritativa de los campos existentes de PlayerCharacter implementada. El host headless comparte el documento JSON v8 con combate, wallet y energías. No representa todavía un guardado integral de partida.

## 1. Propiedad

PlayerCharacter sigue siendo el dueño de la identidad, clase, baseline inicial de atributos, atributos permanentes actuales y ciclo de vida. IPlayerCharacterRepository es un puerto de persistencia; JsonPlayerCharacterRepository serializa y restaura esos datos sin convertirse en su autoridad de dominio.

## 2. Datos persistidos

Cada registro contiene:
- identidad estable (EntityId);
- clase permanente;
- indicador de ciclo de vida activo/retirado;
- ocho atributos iniciales del personaje;
- ocho atributos permanentes actuales.

El baseline inicial se guarda como dato histórico. Al restaurar, no se vuelve a calcular a partir de PlayerClassDefaults: así una modificación futura de los valores iniciales de clase no cambia el nivel de un personaje ya creado.

El nivel continúa derivándose de la diferencia entre atributos actuales e iniciales; no se persiste como una segunda fuente de verdad.

## 3. Formatos y atomicidad

Hay dos adaptadores con responsabilidades diferentes:

- JsonPlayerCharacterRepository es el adaptador independiente por personaje. Mantiene su propio esquema de documento.
- El host HeadlessCombatRuntime utiliza JsonCombatTemporalStateStore como implementación compartida de IPlayerCharacterRepository y de los puertos de combate, wallet y energías.

El documento compartido activo es **JSON v8**. La versión del adaptador independiente no debe confundirse con la versión del documento compartido.

El almacén compartido escribe el documento completo a un archivo temporal del mismo directorio, fuerza el contenido al disco y reemplaza el destino. El control de concurrencia se limita a una instancia del almacén dentro de un proceso; no ofrece bloqueo entre procesos o instancias independientes.

LoadAll devuelve personajes en orden determinista de identidad. Load devuelve null si el registro no existe; documentos corruptos, versiones desconocidas o invariantes inválidas producen InvalidDataException.

## 4. Restauración e invariantes

La rehidratación usa PlayerCharacter.Restore, que:
1. conserva la identidad y clase;
2. restaura el baseline original;
3. restaura atributos actuales y valida que ninguno sea inferior al baseline;
4. restaura el estado activo/retirado;
5. deja que Level se derive de los atributos restaurados.

La restauración del personaje no reinicializa recursos de combate ni altera el almacén temporal. Esos datos siguen perteneciendo a ICombatTemporalStateStore.

## 5. Límites actuales

El documento compartido v8 contiene personaje, wallet de Almas, seis pools de energía y estado temporal de combate. No es todavía un guardado completo del personaje o del mundo. No incluye todos los dominios de progresión, equipo, inventario, habilidades, heridas, efectos, compañeros, misiones, reputación, Nemesis ni mundo.

La transacción de progresión ya puede confirmar atributos, débito de Almas, estado de combate y PlayerEnergyState cuando existe un estado energético persistido. La operación no incluye inventario, equipo, habilidades ni otros dominios.

La siguiente fase debe incorporar los dominios mediante sus propios snapshots y coordinadores de transacción, sin transferir propiedad ni duplicar datos derivados.

## 6. Pruebas

Las pruebas de persistencia cubren round-trip de identidad, clase, baseline, atributos actuales, nivel y ciclo de vida; reemplazo de registros; orden determinista; rechazo de versiones desconocidas e invariantes inválidas; eliminación aislada y limpieza de archivos temporales.
