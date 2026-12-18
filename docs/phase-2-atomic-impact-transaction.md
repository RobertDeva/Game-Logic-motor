# Fase 2 — atomicidad global del impacto de combate

**Estado:** fase integrada en `main` mediante PR #13, fusionada el 11 de diciembre de 2026.  
**Rama de implementación:** `phase-2/atomic-impact-transaction-main`  
**Commit validado:** `5f0a337a2972a26c6bc4a8a2e9350eff331619c0`  
**Merge:** `5e7a9ac5947fa17e6817e258fec39ae7542dad58`  
**CI:** workflow de pull_request #48681844718 finalizó correctamente.  
**Alcance:** Mythical Exodus / `Game-Logic-motor` exclusivamente.

## Objetivo

Un impacto puede modificar al defensor y también al atacante. El caso representativo es el bloqueo perfecto, donde la resonancia distribuye presión de Postura a ambos participantes. Ambos cambios deben confirmarse como una sola transacción lógica.

## Garantía existente verificada

`ICombatTemporalStateStore.CommitImpactBatch` recibe todas las mutaciones con sus revisiones esperadas. Los adaptadores comprueban todas las revisiones antes de confirmar el lote. Si una revisión es obsoleta, se rechaza el lote completo: ningún combatiente cambia y no se crea una entrada de outbox.

En los adaptadores legacy JSON/SQLite, el documento actualizado —estados de los participantes, ledger de `ImpactId` y outbox— se persiste antes de actualizar las estructuras en memoria. SQLite confirma el documento en una transacción. El runtime modular SAVE-01 de PR #96 no persiste este estado de encuentro en el snapshot player-owned: utiliza un almacén temporal en memoria y descarta la ejecución interrumpida.

## Entrega posterior

Después de confirmar el lote, el dispatcher entrega las actualizaciones de elegibilidad y el evento de impacto desde el outbox. Si la publicación falla, ambos estados permanecen confirmados juntos y la entrada queda pendiente para reintento. No se intenta revertir un estado ya persistido ni se aplica por segunda vez la mutación al reintentar.

La entrega externa es al menos una vez: el consumidor de eventos debe deduplicar por `ImpactId`. No se afirma una transacción distribuida entre SQLite y un Event Bus externo.

## Pruebas añadidas

- **Memoria:** atacante válido + defensor con revisión obsoleta. El lote se rechaza y ambos estados conservan revisión y recursos originales; el outbox queda vacío.
- **SQLite:** el mismo fallo no deja cambios parciales. Después se repite el lote con ambas revisiones válidas; se reabre el almacén y se comprueba que los dos estados, sus revisiones y la única entrada de outbox sobrevivieron juntos.
- La prueba durable verifica que las dos identidades aparecen en las actualizaciones de elegibilidad de la entrada pendiente.

## Límites

- No se cambian fórmulas de daño, resonancia, resistencia, deuda de impacto, presión de Postura ni ventanas de bloqueo.
- No se cambia la semántica de entrega idempotente del outbox.
- Estas pruebas verifican el contrato de atomicidad de los almacenes y su persistencia. No sustituyen la futura validación integral del host, scheduler ni todos los perfiles de jugador, enemigos, élites, jefes y colosos.
- La compactación del ledger y el coste de persistencia completa permanecen como seguimiento separado.
