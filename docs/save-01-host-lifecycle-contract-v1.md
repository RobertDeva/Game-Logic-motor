# SAVE-01 — contrato pendiente del host y bloqueo de implementación

**Estado:** análisis de bloqueo; SAVE-01 continúa sin implementar.

Este documento concreta por qué no es seguro añadir todavía una API de guardado seguro al host de combate actual y qué contratos deben existir antes de hacerlo.

## 1. Hechos verificados en la implementación

- `HeadlessCombatRuntime` carga `ICombatRuntimeCheckpointStore.LoadRuntimeCheckpoint()` durante su construcción y restaura el scheduler, el runtime de acciones, el estado espacial, el ledger de impactos, el tracker de contacto, las políticas de admisión y el journal de tick pendiente.
- El checkpoint operativo se almacena actualmente en el mismo documento durable que el estado temporal de combate, los personajes, los wallets de Almas y las energías.
- `JsonCombatTemporalStateStore` implementa simultáneamente los repositorios de personaje, wallet, energía, estado temporal, transacciones de progreso y checkpoint operativo.
- Los métodos de persistencia directa de personaje, wallet y energía escriben el documento compartido. `IGameSaveTransactionStore` protege ciertas transiciones coordinadas, pero no constituye por sí solo una puerta de guardado seguro para todas las mutaciones.
- El scheduler puede informar sobre acciones activas y metadatos de combatientes. El store temporal mantiene combatientes activos para procesar recursos temporales. Ninguna de estas nociones, por separado, es un contrato autoritativo del ciclo de vida completo de un encuentro ni del estado seguro del jugador.
- El agregado actual no contiene el mundo completo. No debe presentarse como snapshot integral de la partida.

## 2. Contratos que faltan

### 2.1 Ciclo de vida autoritativo del encuentro

El host necesita una fuente única que pueda responder, como mínimo:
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

Las operaciones internas necesarias para la consistencia del combate deben seguir persistiendo su journal operacional, pero en almacenamiento/namespace separado del snapshot recuperable por el jugador.

### 2.4 Snapshot y restauración

Antes de activar SAVE-01, el host debe definir qué estado constituye la partida recuperable en esta fase del proyecto. El snapshot debe incluir todos los dominios que ya sean autoritativos y necesarios para reanudar esa partida; los dominios aún no implementados deben declararse explícitamente fuera de alcance.

El inicio normal de una partida debe cargar exclusivamente el último snapshot seguro. El constructor del runtime de combate no puede convertir el checkpoint operacional en una opción de continuación de partida. La recuperación técnica del journal debe quedar aislada del flujo de inicio del jugador.

## 3. Secuencia de implementación requerida

1. Definir e implementar el contrato de ciclo de vida del encuentro en el host que realmente posee los encuentros.
2. Definir e implementar el contrato de estado seguro del jugador/mundo, sin deducirlo del scheduler.
3. Inventariar y redirigir todas las mutaciones persistentes de personaje, wallet y energía a la frontera de aplicación apropiada.
4. Introducir un snapshot seguro independiente y almacenamiento operacional separado, con revisiones/atomicidad adecuadas.
5. Cambiar el inicio normal para restaurar únicamente el snapshot seguro.
6. Añadir pruebas de rechazo durante combate, rechazo en estado no seguro, aceptación en estado seguro, interrupción/reinicio, aislamiento del checkpoint operacional, idempotencia de impactos, outbox y conflictos de revisión.

## 4. Criterio para desbloquear SAVE-01

No comenzar la implementación del guardado recuperable del jugador hasta que el host pueda proporcionar los contratos de los apartados 2.1 y 2.2, y se haya identificado el propietario de todas las escrituras persistentes descritas en 2.3.

Esto no impide conservar ni mejorar los checkpoints internos del runtime para simulación, diagnóstico, determinismo o recuperación técnica. Sí impide exponerlos como guardados desde los que el jugador pueda reanudar una partida en mitad de un combate.

**Conclusión:** SAVE-01 sigue pendiente. Este documento registra un bloqueo real y una secuencia de salida; no declara completada la regla ni introduce una implementación parcial que pueda eludirse.
