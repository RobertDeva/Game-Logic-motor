# Fase 1 — campaña de ciclo de vida y memoria

**Estado:** fase técnicamente validada e integrada en `main`.  
**Rama de implementación:** `phase-1/lifecycle-memory-stress`  
**PR:** [#81](https://github.com/RobertDeva/Game-Logic-motor/pull/81), cerrada y fusionada el 14 de diciembre de 2026.  
**Merge:** `d9b1341877a88ee5b4b0fd46667e86dcd11f75f7`  
**HEAD validado:** `03c52c792cbad5915d3cd708433c2d333578ecfe`.  
**Objetivo:** comprobar entrega, idempotencia y liberación de datos transitorios del outbox bajo carga sostenida y fallos recuperables.

No se modifican reglas de combate ni semántica de producción; esta fase añade pruebas, mediciones y documentación.

## Cobertura

### Lote de 2.000 impactos con fallo intermedio

`CombatImpactOutboxDispatcherTests.Large_outbox_batch_retries_after_mid_stream_failure_without_losing_or_duplicating_events`:

- Prepara 2.000 entradas únicas en el almacén en memoria.
- El consumidor acepta el impacto 513 y simula un fallo antes de que el dispatcher pueda completar el ACK durable.
- Verifica que los primeros 512 quedan confirmados y que 1.488 permanecen pendientes.
- El reintento procesa el sufijo en orden; el impacto 513 se vuelve a intentar, pero el consumidor idempotente no lo acepta dos veces.
- Cada ID recibe exactamente un ACK y un despacho posterior no produce entregas.

Se usan mutaciones vacías para aislar el ciclo de publicación/ACK. La prueba previa de entrega fallida sigue verificando que la revisión del combatiente no se aplica dos veces.

### Recuperación SQLite tras reinicio

`CombatImpactOutboxDispatcherTests.Sqlite_outbox_survives_restart_and_resumes_after_acceptance_before_acknowledgement`:

- Persiste 128 entradas.
- Simula aceptación por el consumidor del impacto 65 antes del ACK durable.
- Deja las primeras 64 confirmadas y 64 pendientes.
- Abre otra instancia del almacén sobre el mismo archivo y verifica la recuperación del sufijo.
- Reanuda con un consumidor idempotente cuyo registro de aceptación representa el estado durable externo que sobrevive al reinicio.
- Confirma las 128 entradas sin pérdida ni duplicación y vuelve a abrir SQLite para comprobar que el outbox está vacío.
- Después del reinicio, vuelve a comprometer un ID ya confirmado y verifica que el ledger durable lo reconoce y no recrea una entrada pendiente.

La prueba cubre la recuperación del outbox; no cubre escritores concurrentes en procesos distintos ni un Event Bus de producción.

### 10.000 ciclos sostenidos

`CombatImpactOutboxDispatcherTests.Sustained_acknowledged_impact_cycles_clear_pending_outbox_and_preserve_idempotency`:

- Compromete y confirma 10.000 impactos únicos.
- Verifica que no queda ninguna entrada pendiente.
- Reintenta los IDs primero y último y confirma que no se recrean entradas.

El ledger de IDs comprometidos permanece intencionalmente para impedir que un impacto antiguo se aplique de nuevo. No se debe podar sin una política segura de expiración/compactación.

### Historial diagnóstico limitado

La prueba existente `Published_impact_diagnostics_retain_only_the_most_recent_bounded_history` procesa 300 impactos en el runtime headless y verifica que `PublishedImpacts` conserva solo los 256 más recientes. Esta cobertura ya existía y se mantiene como protección contra crecimiento del historial diagnóstico.

## Medición de memoria y resultados publicados

La medición de memoria retenida está separada del benchmark de rendimiento para no introducir GC completo forzado en cada invocación cronometrada:

Ejecución CI #744, .NET 8.0.34, Ubuntu 26.04.1 LTS, BenchmarkDotNet 0.14.0 (ShortRun, tres iteraciones):

| Impactos | Media | Desviación estándar | Asignado |
|---:|---:|---:|---:|
| 1.000 | 1,042 ms | 0,0070 ms | 466,58 KB |
| 10.000 | 17,346 ms | 0,2788 ms | 4.339,59 KB |

Los resultados corresponden al almacén en memoria; no representan la ruta durable SQLite/JSON. Los informes CSV, Markdown y HTML se publicaron en el artefacto `mythical-exodus-performance-744`.

- `ImpactOutboxLifecycleBenchmarks.CommitAndAcknowledgeBatch` utiliza BenchmarkDotNet y `MemoryDiagnoser` para medir asignaciones y coste del lote, con 1.000 y 10.000 impactos.
- `CombatImpactOutboxDispatcherTests.Acknowledged_outbox_releases_pending_entries_and_reports_retained_ledger_memory` ejecuta 10.000 ciclos, fuerza GC completo antes y después, verifica que el outbox está vacío y escribe en la salida de xUnit una estimación de memoria administrada retenida.
- La medición retenida incluye el almacén y el ledger de IDs comprometidos; no representa memoria de entradas pendientes.
- El valor de memoria retenida es diagnóstico y dependiente del runtime; no se usa como umbral rígido de test.

## Hallazgo de persistencia y límite explícito

La inspección de `JsonCombatTemporalStateStore.Persist` confirma que cada persistencia construye el documento completo, ordena y serializa todos los IDs comprometidos y todas las entradas pendientes, y escribe el documento completo. Además, `CommitImpactBatch` construye una copia del conjunto de IDs antes de persistirlo. Por tanto, el ledger crece con el historial y el coste de persistencia puede crecer con ese historial.

Esto no se cambia en esta fase: eliminar IDs podría romper idempotencia, y reemplazar el formato/estrategia de persistencia sería un cambio arquitectónico distinto. Se registra como seguimiento obligatorio antes de cargas de producción largas: medir el coste durable con SQLite/JSON y diseñar una política de checkpoint o compactación que preserve la deduplicación tras reinicios. El benchmark actual mide el almacén en memoria; no se debe presentar como medición del coste durable.

## Criterios de aceptación

- Ningún impacto comprometido se pierde antes de completar la entrega requerida.
- La repetición del mismo `ImpactId` no duplica efectos en un consumidor idempotente.
- El ACK ocurre después de que el almacén confirme la retirada de la entrada.
- Un fallo intermedio deja pendiente solo la entrada fallida y el sufijo no procesado.
- Reintentar no vuelve a aplicar la mutación de estado.
- El historial diagnóstico headless queda limitado a 256 resultados.
- Las entradas del outbox desaparecen después del ACK durable.
- La memoria transitoria del outbox no retiene todas las entradas históricas confirmadas.
- La retención del ledger de idempotencia queda explícita y no se elimina sin una política segura.
- Las cifras de benchmark se publican como mediciones, no como umbrales funcionales frágiles.

## Validación final — completada

- CI del HEAD #744 finalizó correctamente: Restore, Build, Test, BenchmarkDotNet y Upload performance reports.
- Los benchmarks de 1.000 y 10.000 impactos fueron inspeccionados y registrados arriba.
- Los informes CSV, Markdown y HTML corresponden al commit validado `03c52c792cbad5915d3cd708433c2d333578ecfe`.
- La prueba diagnóstica de memoria retenida pasó en Test; su estimación se registra en la salida de xUnit y no se usa como umbral rígido.
- PR #81 fue fusionada en `main` mediante `d9b1341877a88ee5b4b0fd46667e86dcd11f75f7`.

El análisis/optimización de persistencia durable y una política de compactación del ledger permanecen como seguimiento arquitectónico separado; no forman parte de la fase ya integrada.

## Límites

- La prueba en memoria no sustituye pruebas de durabilidad SQLite.
- El ledger comprometido puede crecer indefinidamente; no se ha implementado compactación.
- El sink headless no es un Event Bus de producción.
- Esta fase no altera fórmulas, atributos, recursos, postura, daño, animaciones ni reglas de combate de Mythical Exodus.
