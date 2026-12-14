# Auditoría documental — reconciliación con main del 13 de diciembre de 2026 (actualización posterior a PR #78 y #79)

**Repositorio:** RobertDeva/Game-Logic-motor  
**Baseline auditado:** main — `0633c3e990209eefd3692a0ecfcebe92df2fedd0`  
**Rama de esta actualización:** `docs/reconcile-pr78-retention-merge`  
**Propósito:** actualizar el baseline documental después de integrar PR #78 (retención acotada del sink headless) y PR #79 (reconciliación documental), conservando los límites exactos de las pruebas y de la persistencia.

## 1. Alcance

Se revisaron README, arquitectura, auditoría arquitectónica y matriz de validación contra `main` en `0633c3e`. Se verificaron los merges de PR #78 y #79 y las ejecuciones post-merge #723 y #724. Esta actualización corrige afirmaciones obsoletas heredadas del corte anterior.

La revisión es dirigida y documental. No afirma una auditoría línea por línea de todo el código ni una ejecución local de pruebas. La referencia de implementación es exclusivamente main en el SHA indicado.

## 2. Discrepancias corregidas

| Documento | Discrepancia | Reconciliación |
|---|---|---|
| README.md | Describía geometría, colisiones y contacto como pendientes; seguía indicando JSON v8 como persistencia activa | Actualizado con geometría arma-cuerpo/arma-arma, tracks, pruebas integradas y SQLite con importación JSON legado |
| docs/architecture.md | Baseline antiguo y afirmación de que no existían hitboxes/consultas geométricas | Actualizado con estado espacial, geometría, barridos, tracks, resolución de choques y límites actuales |
| docs/architecture-audit.md | Referencia a PR #47 y a una etapa anterior al combate geométrico, SQLite y pruebas integradas | Reauditado contra main posterior a PR #77 |
| docs/complete-mechanics-validation-matrix.md | Baseline antiguo y ausencia de evidencia de PR #73, #74 y #77 | Reconciliada con la evidencia integrada y límites precisos de cada escenario |
| README y arquitectura | Persistencia JSON v8 presentada como almacenamiento durable activo | Corregido: SQLite es persistencia de partidas; JSON legado se importa y JSON authored/static sigue siendo contenido |
| Documentación de ciclo de vida | Describía PR #78 como abierta y fuera del baseline después de su merge | Se actualiza la matriz y el contrato para reflejar la retención acotada integrada |

## 3. Evidencia incorporada

### PR #72 — persistencia SQLite
SQLite incorpora persistencia de partidas con múltiples slots, transacciones, control de revisión e importación JSON legado. Los catálogos authored/static continúan en JSON. Esto no convierte el almacenamiento en guardado completo del mundo ni persiste todavía el estado espacial.

### PR #73 — integración runtime de choques
Dos tracks activos de armas pasan por el runtime espacial y ejercitan detección/resolución de choque arma-arma. El contrato de choque no autoriza atribuir daño, impulso de actor, desarme o bind persistente.

### PR #74 — intercambio de dos jugadores
El primer impacto utiliza track de arma y contacto geométrico arma-cuerpo. El bloqueo mantenido evita daño a Vitalidad y aplica presión de Postura. Al liberar input, la acción Block comprometida completa su ciclo y el contraataque queda encolado. El contraataque posterior causa daño mediante la ruta de impacto programado; no se afirma que tenga un segundo barrido geométrico. Es un intercambio corto, no un duelo completo.

### PR #77 — campaña integrada
Cuatro escenarios prueban transiciones de fases de jefe, cadena de Muertebendita y retiro de Nemesis, derrota/resurrección/promoción del mismo registro Nemesis, y procesamiento ordenado de 32 impactos con outbox/reintento sin duplicación. No equivalen a los diez escenarios de la matriz.

## 4. PR #78 — retención acotada integrada en main

PR #78 (`Bound headless combat impact event memory retention`) está fusionada en `main` mediante `7c8db946a9227c001a179a212f59422fb23feb69`. El sink headless usa una cola diagnóstica con capacidad fija de 256 resultados; cuando se llena, descarta el resultado más antiguo. Los IDs de impacto permanecen en el conjunto de deduplicación mientras esperan ACK durable y se liberan cuando el dispatcher confirma la entrega al store. Esto evita retener indefinidamente el historial diagnóstico y conserva la idempotencia de reintentos pendientes.

La ejecución de PR #78, workflow #720 (`49178180891`), terminó con éxito. La ejecución post-merge de `main` #723 (`49183330310`) también terminó con éxito: Restore, Build, Test, benchmarks y publicación de informes. Por tanto, la retención de 256 resultados y el ACK de IDs forman parte del baseline actual.

## 5. Estado técnico que debe permanecer explícito

- La geometría arma-cuerpo y arma-arma existe; no toda ruta de impacto programado implica generación geométrica de contacto.
- El test PR #74 usa geometría real en el primer impacto; el contraataque posterior usa la ruta de impacto programado.
- Los 32 movimientos y 1,354 keyframes de espada larga son tracks lógicos validados, no animación visual reproducida.
- El resolver de choques clasifica contactos; no crea impulso, daño, desarme ni bind persistente.
- PR #77 incorpora cuatro escenarios de campaña, no la campaña completa de diez escenarios.
- SQLite guarda los dominios integrados, no todo el mundo; el estado espacial permanece fuera del guardado actual.
- Los sinks headless no son un Event Bus de producción.
- PR #78 está integrada en el baseline; la política de retención no convierte el sink en un Event Bus de producción.

## 6. Documentos reconciliados en esta rama

- README.md
- docs/architecture.md
- docs/architecture-audit.md
- docs/complete-mechanics-validation-matrix.md
- docs/repository-documentation-audit-2026-12-13-current-main.md (este documento, actualizado tras PR #78 y #79)

Las especificaciones detalladas de espada larga, movimiento espacial y choque se conservaron como contratos especializados; esta revisión no cambia sus reglas normativas.

## 7. PR #35 anterior

PR #35 sigue siendo un borrador basado en un estado histórico y no debe fusionarse sin reconciliación. Esta rama nueva parte del main actual y contiene una actualización consolidada. Una vez revisada esta PR, el borrador #35 debe cerrarse como sustituido para evitar dos cambios documentales competidores.

## 8. Regla de mantenimiento

1. Toda PR que cambie capacidades de runtime actualiza el documento específico del subsistema.
2. Si cambia el estado de una capacidad, actualizar matriz y auditoría arquitectónica.
3. Actualizar README cuando cambie el resumen público, la arquitectura o la persistencia.
4. Distinguir siempre: diseñado, especificado, implementado, integrado y validado.
5. No atribuir a main cambios que solo existen en ramas/PR abiertas; al fusionar una capacidad, actualizar de inmediato el baseline y retirar los estados pendientes obsoletos.
6. Las pruebas deben describirse según la ruta real ejecutada; no generalizar un escenario a rutas que no ejercitó.
7. Mantener los límites de persistencia, atomicidad, idempotencia y ciclo de vida explícitos.
