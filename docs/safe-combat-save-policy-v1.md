# Política de guardado en límites seguros — v1.0

**Proyecto:** Mythical Exodus  
**Estado:** implementada en el runtime headless y en el almacén compartido; pendiente de validación CI mediante PR.

## 1. Regla funcional

Una partida nunca se guarda mientras un encuentro de combate está en curso. Los únicos puntos de guardado definidos por esta política son:

- **Descanso:** el host solicita explícitamente el guardado en un punto de descanso y fuera de combate.
- **Finalización del combate:** una vez resueltos todos los impactos y fases temporales, y cuando el scheduler no conserva acciones activas ni en cola, se confirma el estado final del encuentro.

No se crean autosaves, checkpoints durables ni puntos de recuperación intermedios durante el combate.

## 2. Comportamiento durante el combate

El estado de combate sigue actualizándose normalmente en memoria. El almacén compartido no escribe al backend durable mientras la sesión de combate esté activa. Esto incluye las mutaciones del estado temporal, reloj lógico, impactos comprometidos, outbox y checkpoints del scheduler/espacio/ledger.

Si el proceso termina inesperadamente durante el combate, esos cambios en memoria se pierden. Al volver a cargar, se obtiene el último documento durable confirmado antes del combate. El runtime no debe reanudar el encuentro interrumpido desde un checkpoint de combate.

La deduplicación de impactos y la consistencia de las transacciones siguen siendo necesarias durante la ejecución; la política de guardado no elimina esas garantías en memoria.

## 3. Ciclo de vida técnico

`IGameSaveLifecycle` expone:

- `BeginCombat()`: suspende escrituras durables.
- `CompleteCombat()`: vuelve a habilitar escrituras y confirma una única instantánea completa del estado final.
- `SaveAtRest()`: confirma el estado actual en un punto de descanso; falla si el combate sigue activo.
- `IsCombatInProgress`: permite al host consultar el límite actual.

`HeadlessCombatRuntime` expone los mismos límites. El runtime también inicia la sesión de guardado de combate antes de registrar el primer checkpoint de una acción programada y antes de avanzar una simulación de combate. El host debe llamar a `CompleteCombat()` cuando el encuentro haya terminado. La operación falla si hay un tick/impacto/etapa temporal pendiente o si quedan acciones activas o en cola.

El host debe llamar a `SaveAtRest()` al activar un descanso. No debe usar el repositorio de guardado para crear puntos intermedios durante una sesión de combate.

## 4. Atomicidad y conflictos

El guardado final reutiliza el documento versionado existente y la transacción SQLite por slot. Se mantienen compare-and-swap por revisión, WAL, validación y migración de JSON heredado. Si el commit final falla por una revisión obsoleta, el almacén conserva la sesión como activa y no declara completado el guardado.

No se modifica el esquema del payload: la política cambia cuándo se escribe, no la forma de los datos.

## 5. Compatibilidad y límites

Los documentos guardados por versiones anteriores podían contener checkpoints de combate porque el comportamiento previo escribía cada mutación. No es posible reconstruir retroactivamente el último estado seguro si ese documento ya fue sobrescrito por un guardado durante un combate. La garantía de esta política aplica a los guardados creados después de su implementación.

El guardado sigue sin representar todavía un snapshot integral del mundo, inventario, equipo, habilidades, misiones, reputación o estado espacial de mundo.

## 6. Validación

Las pruebas del almacén SQLite deben demostrar que:

1. las mutaciones durante combate no cambian el slot durable;
2. un checkpoint temporal escrito durante combate no aparece al reabrir el slot;
3. `CompleteCombat()` confirma el último estado de memoria;
4. `SaveAtRest()` se rechaza durante combate;
5. `SaveAtRest()` funciona fuera de combate;
6. el control de revisión SQLite sigue rechazando escritores obsoletos.
