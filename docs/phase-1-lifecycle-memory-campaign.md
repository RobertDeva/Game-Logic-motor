# Fase 1 — campaña de ciclo de vida y memoria

**Estado:** en curso. CI de la revisión anterior completó restore, build, tests, BenchmarkDotNet y publicación de informes; la campaña nueva de 10.000 ciclos aún debe pasar por CI.  
**Rama de trabajo:** `phase-1/lifecycle-memory-stress`  
**Objetivo:** verificar que el procesamiento y la publicación de impactos conservan la entrega, la idempotencia y la liberación de datos transitorios bajo cargas repetidas y fallos recuperables.

Esta fase no modifica las reglas de combate ni cambia la semántica del outbox. Añade validación alrededor de los contratos existentes.

## Alcance

1. Procesar lotes de miles de entradas del outbox.
2. Simular un fallo después de que el consumidor acepte un evento, pero antes de que el dispatcher confirme durablemente la entrada.
3. Reintentar desde el primer elemento pendiente sin volver a aplicar el estado ya comprometido.
4. Verificar orden, ausencia de pérdida, ausencia de duplicación y ACK únicamente después de retirar durablemente la entrada.
5. Validar por separado la retención diagnóstica acotada del sink headless y la retirada de entradas pendientes.
6. Medir memoria retenida y asignaciones en ciclos sostenidos; los tiempos de benchmark no son assertions de corrección.
7. Distinguir la cola transitoria del outbox del ledger de IDs comprometidos, cuya retención respalda la idempotencia.

## Cobertura incorporada en esta entrega

### Lote de 2.000 eventos con fallo intermedio

`CombatImpactOutboxDispatcherTests.Large_outbox_batch_retries_after_mid_stream_failure_without_losing_or_duplicating_events`:

- Prepara 2.000 entradas con identificadores únicos en el almacén de referencia en memoria.
- El consumidor acepta el evento 513 y simula un fallo antes de que el dispatcher pueda confirmar su entrega.
- Comprueba que las primeras 512 entradas quedaron confirmadas y que las 1.488 restantes siguen pendientes.
- Reintenta el dispatcher y verifica que todas las entradas se confirman en el orden original.
- Verifica que el evento 513 se vuelve a intentar, pero no se acepta dos veces.
- Comprueba que cada identificador recibe exactamente un ACK y que un despacho adicional no produce entregas.

La prueba usa mutaciones vacías deliberadamente: aísla el ciclo de vida de publicación/ACK del outbox y no pretende demostrar el rendimiento de las transacciones de combate con mutaciones de personajes. La prueba existente de fallo de entrega sigue cubriendo que la revisión del estado del combatiente no vuelve a incrementarse durante el reintento.

### Recuperación del outbox SQLite después de reinicio

`CombatImpactOutboxDispatcherTests.Sqlite_outbox_survives_restart_and_resumes_after_acceptance_before_acknowledgement`:

- Persiste 128 entradas en un slot SQLite.
- Simula el fallo después de que el consumidor acepte la entrada 65 y antes de su ACK durable.
- Confirma las primeras 64 entradas y deja 64 pendientes.
- Abre una nueva instancia del almacén desde el mismo slot y verifica que el sufijo pendiente se reconstruye.
- Reutiliza un consumidor idempotente que conserva su registro de aceptación, simulando un consumidor externo durable que sobrevive al reinicio del runtime.
- Reanuda la entrega, confirma las 128 entradas exactamente una vez y vuelve a abrir SQLite para verificar que no queda outbox pendiente.

Esta prueba valida la recuperación durable del outbox, no la sincronización de dos runtimes escribiendo simultáneamente ni la durabilidad de un Event Bus de producción.

### 10.000 ciclos de compromiso y ACK

`CombatImpactOutboxDispatcherTests.Sustained_acknowledged_impact_cycles_clear_pending_outbox_and_preserve_idempotency`:

- Ejecuta 10.000 compromisos de impacto con IDs únicos en el almacén en memoria.
- Confirma el ACK y la retirada de cada entrada del outbox antes de continuar.
- Verifica al final que no queda ninguna entrada pendiente.
- Reintenta dos IDs ya confirmados (el primero y el último) y comprueba que no se recrean entradas en el outbox.

Esta prueba no pretende medir bytes retenidos ni el rendimiento de persistencia. Comprueba el límite funcional entre dos tipos de retención: las entradas pendientes deben desaparecer tras el ACK; los IDs comprometidos permanecen en el ledger de idempotencia para impedir que un impacto antiguo vuelva a aplicarse.

## Contratos de aceptación de la fase

- Ningún impacto comprometido desaparece antes de completar la entrega requerida.
- Una entrega repetida del mismo `ImpactId` no duplica efectos en un consumidor idempotente.
- El ACK se ejecuta solo después de que el almacén confirme la retirada durable de la entrada.
- Un fallo intermedio deja pendientes únicamente la entrada fallida y el sufijo aún no procesado.
- Reintentar no vuelve a aplicar la mutación de estado del impacto.
- El historial diagnóstico del sink permanece limitado a su capacidad documentada de 256 resultados.
- Las entradas transitorias del outbox desaparecen después del ACK durable.
- El ledger de IDs comprometidos puede crecer con el historial de impactos; es retención intencional de idempotencia y requiere una política de compactación/expiración segura antes de poder acotarse.
- La memoria retenida de estructuras transitorias no debe crecer proporcionalmente al número total de eventos ya confirmados.
- Los resultados de benchmark se informan aparte; no se usan umbrales de tiempo ruidosos de CI como assertions funcionales.

## Trabajo pendiente para cerrar la fase

1. Repetir CI sobre el commit que incorpora la campaña sostenida de 10.000 ciclos.
2. Probar explícitamente el límite de 256 resultados del sink headless y la retirada de cualquier estado temporal de entrega.
3. Ejecutar `ImpactOutboxLifecycleBenchmarks` con lotes de 1.000 y 10.000 impactos. `MemoryDiagnoser` registrará bytes asignados y memoria por operación; el método devuelve el tamaño final del outbox (debe ser cero). El ledger de IDs se conserva durante la vida de cada almacén medido, por lo que los resultados incluyen el coste de esa retención intencional.
4. Complementar el benchmark con una medición de memoria administrada retenida después de GC para separar memoria viva de asignaciones acumuladas.
5. Medir por separado el coste de crecimiento del ledger durable de IDs comprometidos y definir si necesita checkpoint/compactación.
6. Publicar resultados reproducibles y actualizar la matriz de validación.

## Límites

- La prueba con almacén en memoria no sustituye las pruebas de durabilidad de SQLite.
- La retención de identificadores comprometidos por el almacén durable puede ser necesaria para idempotencia; no debe eliminarse para reducir memoria sin un contrato de expiración seguro.
- El sink headless no es un Event Bus de producción.
- Esta entrega no cierra la Fase 1: incorpora estrés con fallo/reintento, recuperación SQLite y una primera prueba de ciclos sostenidos; todavía falta la medición de memoria y la validación del estado temporal de entrega.
