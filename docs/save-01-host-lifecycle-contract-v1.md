# SAVE-01 — contrato pendiente del host y bloqueo de implementación

**Estado:** frontera de escritura segura parcial implementada; el contrato de autorización del host ya está definido y se exige para guardar, pero SAVE-01 continúa incompleto hasta que el host/mundo proporcione su implementación autoritativa y se integre el snapshot independiente.

Este documento concreta por qué no es seguro añadir todavía una API de guardado seguro al host de combate actual y qué contratos deben existir antes de hacerlo.

## 1. Hechos verificados en la implementación

- `HeadlessCombatRuntime` ya no rehidrata checkpoints operativos al crear una nueva sesión. El nuevo límite de guardado también impide escribir el documento durable mientras el combate está activo. Los documentos heredados anteriores a este límite pueden contener datos de combate ya persistidos y requieren una política de migración; no se puede reconstruir retroactivamente un snapshot seguro que haya sido sobrescrito.
- El checkpoint operativo se almacena actualmente en el mismo documento durable que el estado temporal de combate, los personajes, los wallets de Almas y las energías.
- `JsonCombatTemporalStateStore` implementa simultáneamente los repositorios de personaje, wallet, energía, estado temporal, transacciones de progreso y checkpoint operativo.
- Los métodos de persistencia directa de personaje, wallet y energía escriben el documento compartido. `IGameSaveTransactionStore` protege ciertas transiciones coordinadas, pero no constituye por sí solo una puerta de guardado seguro para todas las mutaciones.
- El scheduler puede informar sobre acciones activas y metadatos de combatientes. El store temporal mantiene combatientes activos para procesar recursos temporales. Ninguna de estas nociones, por separado, es un contrato autoritativo del ciclo de vida completo de un encuentro ni del estado seguro del jugador.
- El agregado actual no contiene el mundo completo. No debe presentarse como snapshot integral de la partida.

## 2. Contratos que faltan

### 2.1 Ciclo de vida autoritativo del encuentro

El host necesita una implementación de `IPlayerSaveSafetyAuthority` en Application, conectada a la fuente única que pueda responder, como mínimo:
- si existe un encuentro que involucra al jugador;
- si ese encuentro está activo, resolviéndose o terminado;
- cuándo se ha confirmado durablemente su terminación;
- qué transición permite abandonar el estado de combate.

No se debe inferir el final del combate de que el scheduler no tenga acciones activas: puede haber pausas entre acciones, enemigos aún presentes o fases de transición. Tampoco se debe inferirlo de que el store temporal no tenga combatientes activos, porque esa colección tiene una finalidad de procesamiento temporal y no representa por sí misma el ciclo de vida del encuentro.

### 2.2 Estado seguro del jugador y del mundo

Debe existir un contrato explícito del host/mundo que determine cuándo el jugador puede guardar. Como mínimo, debe poder distinguir:
- combate terminado;
- transición o resolución posterior al combate todavía pendiente;
- estado seguro confirmado.

El repositorio actual no modela todavía ubicaciones, zonas seguras, transiciones del mundo ni un agregado de mundo que pueda certificar esa condición. No se deben inventar reglas como «no hay acciones activas» o «el jugador está fuera del scheduler» para sustituir ese dato.

### 2.3 Propietario de la frontera de guardado

La capa de aplicación debe ofrecer una única operación de guardado del jugador, autorizada por el ciclo de vida y el estado seguro. Las escrituras directas de personaje, wallet y energía no pueden seguir siendo rutas alternativas para modificar el snapshot recuperable.

Los datos operativos o diagnósticos que se decida conservar deben usar un namespace separado y no pueden reconstruir ni reanudar un combate interrumpido. La consistencia e idempotencia durante una sesión siguen siendo necesarias, pero no convierten el encuentro interrumpido en progreso recuperable.

### 2.4 Snapshot y restauración

Antes de activar SAVE-01, el host debe definir qué estado constituye la partida recuperable en esta fase del proyecto. El snapshot debe incluir todos los dominios que ya sean autoritativos y necesarios para reanudar esa partida; los dominios aún no implementados deben declararse explícitamente fuera de alcance.

El inicio normal de una partida debe cargar exclusivamente el último snapshot seguro. Ningún checkpoint, journal, acción pendiente o estado espacial de combate puede convertirse en una opción de continuación del encuentro interrumpido. Los datos diagnósticos pueden consultarse, pero no rehidratar el combate.

## 3. Secuencia de implementación requerida

1. Implementar `IPlayerSaveSafetyAuthority` en el host que realmente posee los encuentros, alimentándolo desde el ciclo de vida autoritativo del encuentro.
2. Conectar la evaluación de seguridad del jugador/mundo a esa autoridad, sin deducirla del scheduler. El contrato de Application ya existe; su implementación de host sigue pendiente.
3. Inventariar y redirigir todas las mutaciones persistentes de personaje, wallet y energía a la frontera de aplicación apropiada.
4. Introducir un snapshot seguro independiente y almacenamiento operacional separado, con revisiones/atomicidad adecuadas.
5. Cambiar el inicio normal para restaurar únicamente el snapshot seguro.
6. Añadir pruebas de rechazo durante combate, rechazo en estado no seguro, aceptación en estado seguro, interrupción/reinicio, aislamiento del checkpoint operacional, idempotencia de impactos, outbox y conflictos de revisión.

## 4. Criterio para desbloquear SAVE-01

No comenzar la implementación del guardado recuperable del jugador hasta que el host pueda proporcionar los contratos de los apartados 2.1 y 2.2, y se haya identificado el propietario de todas las escrituras persistentes descritas en 2.3.

Esto no impide conservar ni mejorar los checkpoints internos del runtime para simulación, diagnóstico, determinismo o recuperación técnica. Sí impide exponerlos como guardados desde los que el jugador pueda reanudar una partida en mitad de un combate.

## 5. Estado de la implementación parcial

Se incorporó `IGameSaveLifecycle` al almacén actual. `BeginCombat()` suspende las escrituras durables; `CompleteCombat()` confirma el estado final únicamente después de resolver ticks y acciones pendientes; `SaveAtRest()` rechaza el guardado durante combate. El host headless entra en la frontera antes de avanzar la simulación o de persistir la primera acción. Al iniciar una nueva sesión, el host no restaura el scheduler, acciones, espacio, ledger de contactos ni journals desde checkpoints operativos.

Esta barrera mantiene el documento durable anterior al combate, pero todavía comparte un almacén con repositorios de personaje, wallet, energía y estado temporal. No sustituye el sistema independiente de secciones versionadas de `MythicalExodus.SaveSystem`, ni elimina las rutas de escritura alternativas fuera de combate. Además, el scheduler vacío solo es una guarda técnica: no certifica por sí mismo que el encuentro haya terminado ni que el mundo esté seguro.

**Conclusión:** SAVE-01 sigue pendiente. Se implementó una protección parcial contra escrituras durante combate; faltan los contratos autoritativos del host, la integración del sistema independiente, el aislamiento físico de los datos operativos y la migración de documentos heredados.

## Host integration status

The host safety contract now has a concrete headless authority and a runtime factory that binds it to the host's combat lifecycle. The world adapter must still supply authoritative encounter-resolution, safe-rest and pending-world-mutation facts.

The independent `.sav` player repository is implemented separately from the legacy combat temporal store. It must not be substituted into the current runtime until the cross-domain progression operation (character, Soul wallet, energy and combatant state) can be committed atomically through one durable snapshot. The migration is intentionally fail-closed rather than using dual-write.
