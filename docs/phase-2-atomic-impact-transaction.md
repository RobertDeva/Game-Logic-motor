# Fase 2 — atomicidad global del impacto de combate

**Estado:** implementación de persistencia existente verificada con nuevas pruebas de regresión.  
**Rama:** `phase-2/atomic-impact-transaction`  
**Base:** `phase-1/lifecycle-memory-stress`  
**Alcance:** Mythical Exodus / `Game-Logic-motor` exclusivamente.

## Objetivo

Un impacto puede modificar al defensor y también al atacante. El caso representativo es el bloqueo perfecto del jugador, donde la resonancia distribuye presión de Postura a ambos participantes. La operación debe aceptar los dos cambios como una sola transacción lógica.

## Garantía comprobada

`ICombatTemporalStateStore.CommitImpactBatch` recibe todas las mutaciones con sus revisiones esperadas. Los adaptadores comprueban todas las revisiones antes de confirmar el lote. Si una revisión es obsoleta, se rechaza el lote completo: ningún combatiente cambia y no se crea una entrada de outbox.

En el adaptador JSON/SQLite, el documento actualizado —estados de los participantes, ledger de `ImpactId` y outbox— se persiste antes de actualizar las estructuras en memoria. SQLite confirma el documento en una transacción. Por tanto, la notificación no precede a la persistencia de ambos participantes.

## Entrega posterior

Después de confirmar el lote, el dispatcher entrega las actualizaciones de elegibilidad y el evento de impacto desde el outbox. Si la publicación falla, ambos estados de combate permanecen confirmados juntos y la entrada queda pendiente para reintento. No se intenta revertir un estado ya persistido ni se aplica por segunda vez la mutación al reintentar.

La entrega externa sigue siendo al menos una vez: el consumidor de eventos debe deduplicar por `ImpactId`. No se afirma una transacción distribuida entre SQLite y un Event Bus externo.

## Pruebas añadidas

- **Memoria:** atacante válido + defensor con revisión obsoleta. El lote se rechaza y ambos estados conservan revisión y recursos originales; el outbox queda vacío.
- **SQLite:** el mismo fallo de revisión no deja cambios parciales. Después se repite el lote con ambas revisiones válidas; se reabre el almacén y se comprueba que los dos estados, sus revisiones y la única entrada de outbox sobrevivieron juntos.
- La prueba durable también verifica que las dos identidades aparecen en las actualizaciones de elegibilidad de la entrada pendiente.

## Límites explícitos

- No se cambian fórmulas de daño, resonancia, resistencia, deuda de impacto, presión de Postura ni ventanas de bloqueo.
- No se cambia la semántica de entrega idempotente de la Fase 1.
- Estas pruebas verifican el contrato de atomicidad de los almacenes y su persistencia. No sustituyen la futura validación integral del host, scheduler, ni todos los perfiles de jugador, enemigos, élites, jefes y colosos.
- La compactación del ledger y el coste de persistencia completa permanecen como seguimiento separado.

## Validación automatizada

La ejecución de CI de esta etapa debe correr contra el HEAD de esta rama y comprobar build, pruebas y benchmark del repositorio completo antes de declarar la fase validada.
