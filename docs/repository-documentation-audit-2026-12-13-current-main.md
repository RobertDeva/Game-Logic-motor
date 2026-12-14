# Auditoría documental — reconciliación con main del 13 de diciembre de 2026

**Repositorio:** RobertDeva/Game-Logic-motor  
**Baseline auditado:** main — 44d100a9840695ea510a236f3830679d1bd5e35e  
**Rama de esta actualización:** docs/reconcile-combat-and-persistence-2026-12-13  
**Propósito:** reconciliar la documentación de arquitectura, estado de implementación y validación con los cambios integrados hasta PR #77, separando expresamente la PR #78 todavía abierta.

## 1. Alcance

Se revisaron README, arquitectura, auditoría arquitectónica, matriz de validación, especificaciones de movimiento espacial, reconstrucción/animación de espada larga y reglas de choque entre armas. Se contrastaron con el historial y estado de las PR #72–#78.

La revisión es dirigida y documental. No afirma una auditoría línea por línea de todo el código ni una ejecución local de pruebas. La referencia de implementación es exclusivamente main en el SHA indicado.

## 2. Discrepancias corregidas

| Documento | Discrepancia | Reconciliación |
|---|---|---|
| README.md | Describía geometría, colisiones y contacto como pendientes; seguía indicando JSON v8 como persistencia activa | Actualizado con geometría arma-cuerpo/arma-arma, tracks, pruebas integradas y SQLite con importación JSON legado |
| docs/architecture.md | Baseline antiguo y afirmación de que no existían hitboxes/consultas geométricas | Actualizado con estado espacial, geometría, barridos, tracks, resolución de choques y límites actuales |
| docs/architecture-audit.md | Referencia a PR #47 y a una etapa anterior al combate geométrico, SQLite y pruebas integradas | Reauditado contra main posterior a PR #77 |
| docs/complete-mechanics-validation-matrix.md | Baseline antiguo y ausencia de evidencia de PR #73, #74 y #77 | Reconciliada con la evidencia integrada y límites precisos de cada escenario |
| README y arquitectura | Persistencia JSON v8 presentada como almacenamiento durable activo | Corregido: SQLite es persistencia de partidas; JSON legado se importa y JSON authored/static sigue siendo contenido |
| Documentación de ciclo de vida | No separaba el cambio de retención propuesto de la implementación de main | Se documenta PR #78 como abierta, fuera del baseline |

## 3. Evidencia incorporada

### PR #72 — persistencia SQLite
SQLite incorpora persistencia de partidas con múltiples slots, transacciones, control de revisión e importación JSON legado. Los catálogos authored/static continúan en JSON. Esto no convierte el almacenamiento en guardado completo del mundo ni persiste todavía el estado espacial.

### PR #73 — integración runtime de choques
Dos tracks activos de armas pasan por el runtime espacial y ejercitan detección/resolución de choque arma-arma. El contrato de choque no autoriza atribuir daño, impulso de actor, desarme o bind persistente.

### PR #74 — intercambio de dos jugadores
El primer impacto utiliza track de arma y contacto geométrico arma-cuerpo. El bloqueo mantenido evita daño a Vitalidad y aplica presión de Postura. Al liberar input, la acción Block comprometida completa su ciclo y el contraataque queda encolado. El contraataque posterior causa daño mediante la ruta de impacto programado; no se afirma que tenga un segundo barrido geométrico. Es un intercambio corto, no un duelo completo.

### PR #77 — campaña integrada
Cuatro escenarios prueban transiciones de fases de jefe, cadena de Muertebendita y retiro de Nemesis, derrota/resurrección/promoción del mismo registro Nemesis, y procesamiento ordenado de 32 impactos con outbox/reintento sin duplicación. No equivalen a los diez escenarios de la matriz.

## 4. Estado de PR #78 — fuera del baseline

En la fecha de corte, PR #78 (Bound headless combat impact event memory retention) permanece abierta. Su propuesta limita el historial diagnóstico a 256 resultados y mantiene IDs de deduplicación solo mientras los impactos están pendientes de ACK durable. El objetivo es preservar idempotencia de reintentos y evitar retención histórica indefinida.

La ejecución completa de GitHub Actions #720 para el SHA aab96e2 terminó con éxito, incluidos Restore, Build, Test, benchmarks y publicación de informes. La PR permanece abierta y no está integrada; por tanto, la documentación de main describe la retención como pendiente y no atribuye al sink actual un límite de 256.

## 5. Estado técnico que debe permanecer explícito

- La geometría arma-cuerpo y arma-arma existe; no toda ruta de impacto programado implica generación geométrica de contacto.
- El test PR #74 usa geometría real en el primer impacto; el contraataque posterior usa la ruta de impacto programado.
- Los 32 movimientos y 1,354 keyframes de espada larga son tracks lógicos validados, no animación visual reproducida.
- El resolver de choques clasifica contactos; no crea impulso, daño, desarme ni bind persistente.
- PR #77 incorpora cuatro escenarios de campaña, no la campaña completa de diez escenarios.
- SQLite guarda los dominios integrados, no todo el mundo; el estado espacial permanece fuera del guardado actual.
- Los sinks headless no son un Event Bus de producción.
- PR #78 no está integrada en el baseline.

## 6. Documentos reconciliados en esta rama

- README.md
- docs/architecture.md
- docs/architecture-audit.md
- docs/complete-mechanics-validation-matrix.md
- docs/repository-documentation-audit-2026-12-13-current-main.md (este documento)

Las especificaciones detalladas de espada larga, movimiento espacial y choque se conservaron como contratos especializados; esta revisión no cambia sus reglas normativas.

## 7. PR #35 anterior

PR #35 sigue siendo un borrador basado en un estado histórico y no debe fusionarse sin reconciliación. Esta rama nueva parte del main actual y contiene una actualización consolidada. Una vez revisada esta PR, el borrador #35 debe cerrarse como sustituido para evitar dos cambios documentales competidores.

## 8. Regla de mantenimiento

1. Toda PR que cambie capacidades de runtime actualiza el documento específico del subsistema.
2. Si cambia el estado de una capacidad, actualizar matriz y auditoría arquitectónica.
3. Actualizar README cuando cambie el resumen público, la arquitectura o la persistencia.
4. Distinguir siempre: diseñado, especificado, implementado, integrado y validado.
5. No atribuir a main cambios que solo existen en ramas/PR abiertas.
6. Las pruebas deben describirse según la ruta real ejecutada; no generalizar un escenario a rutas que no ejercitó.
7. Mantener los límites de persistencia, atomicidad, idempotencia y ciclo de vida explícitos.
