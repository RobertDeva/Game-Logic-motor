# Cierre técnico de combate espacial — estado verificable

**Fecha de revisión:** 13 de diciembre de 2026  
**Base:** `main` después de PR #71 y PR #72

## Estado por capacidad

| Capacidad | Estado en el código de esta rama | Evidencia / límite |
|---|---|---|
| Geometría arma-cuerpo | Implementada | Perfiles explícitos de esfera/cápsula; detector actual y barrido entre snapshots. |
| Geometría arma-arma | Implementada como detector de evidencia | Devuelve partes, manifold, cinemática, zonas de hoja y fracción temporal. No resuelve fuerzas ni interrupciones. |
| Broad phase | Implementada | Sweep-and-prune determinista y filtrado conservador por forma antes de narrow phase. |
| Submuestreo adaptativo por traslación relativa | Implementado | El barrido arma-cuerpo considera el máximo desplazamiento de extremos tanto del arma como del defensor; arma-arma considera ambas armas. Hasta 256 subdivisiones; exceder el límite falla explícitamente. |
| Velocidad de punto de contacto | Implementada para muestras anterior/actual | La velocidad relativa se calcula en los puntos de contacto transformados; no reconstruye la curva angular continua entre muestras. |
| Calidad de corte/estocada | Validador implementado | Corte: ±65°, mínimo 2 m/s y multiplicador 0,65 por debajo de 3 m/s; estocada: ±18° y mínimo 1,5 m/s. |
| Rearme de contacto | Implementado | Tracker independiente del ledger; separación superficial mínima normativa de 0,08 m. |
| Un impacto por objetivo/acción | Implementado | Ledger indexado por instancia de acción y objetivo. |
| Trayectorias de los 32 movimientos de espada larga | Implementadas como tracks lógicos authored | `content/weapon-arts/longsword.motion.v1.json` contiene 32 tracks y 1.354 keyframes a 60 Hz, con origen, base local, dirección de filo, eje de punta y fase. Loader estricto y pruebas de cobertura/ortonormalidad. No es animación esquelética visual ni motion capture. |
| Interpolación angular continua | No implementada | El barrido interpola extremos geométricos entre muestras; no reconstruye una curva angular no suministrada. |
| Resolución lógica del choque entre armas | Implementada dentro del alcance aprobado | Clasifica contacto, zona de hoja, severidad, ventaja y elegibilidad de bind. No aplica daño, impulso, cancelación ni control del actor; bind no persiste como estado. |
| Perfiles corporales por especie | No completos | El motor admite mapas explícitos; faltan datos anatómicos authored para las especies. |
| Perfilado de producción broad phase | No medido en esta revisión | Hay objetivos de encuentro, pero no resultados reproducibles de benchmarks ejecutados aquí. |
| Pruebas de integración | Cobertura principal implementada; límites documentados | Hay pruebas de runtime para contacto arma-cuerpo, movimiento relativo, carga de tracks y resolución de choque programada entre dos acciones activas; además, pruebas de geometría, defensa, COMBAT-002, ledger y rearme. No se afirma cobertura de todas las combinaciones simultáneas posibles. |
| Persistencia de partida | SQLite fusionado en PR #72 | El estado agregado compartido se guarda como documento versionado dentro de SQLite, con ranuras independientes, transacción completa, importación JSON v1–v8 y control optimista de revisiones. Los repositorios JSON independientes (p. ej. Nemesis) conservan su contrato propio. |

## Contrato para trayectorias de espada larga

Cada uno de los 32 movimientos conserva su identidad, duración, ventanas, desplazamiento raíz, objetivos y resultados actuales. Para certificar ejecución física también requiere datos authored vinculados al identificador de acción:

- Pose local exacta de arma en cada tick lógico y, cuando el cambio angular dentro del tick lo requiera, muestras temporales adicionales explícitas.
- Orientación activa del filo y plano de corte para cortes.
- Eje de estocada e intención de alineación para estocadas.
- Procedencia/versionado del clip o fuente de autoría y unidades.
- Validación de continuidad, ortonormalidad, monotonía temporal y cobertura de ventanas activas.

No se sintetizan keyframes desde desplazamiento raíz, sectores objetivo, nombre de técnica ni ventanas activas. Esos campos no determinan de forma unívoca una pose tridimensional ni una orientación de filo.

## Criterios de aceptación para certificar cierre

1. Los 32 movimientos tienen perfiles físicos authored completos y pasan un validador de cobertura temporal.
2. El barrido entre muestras por tick está implementado y probado para traslación; no reconstruye rotación angular continua dentro del tick. El asset actual aporta muestras exactas a 60 Hz y falla cerrado si falta una muestra. No se certifica una cota angular sub-tick ni se inventan muestras intermedias.
3. Se prueban contacto de armas con movimiento de ambos combatientes, resolución runtime de pares de acciones activas, deduplicación de pares, contacto de cuerpo y rearme. La exhaustividad combinatoria de colisiones simultáneas queda fuera del cierre.
4. La ruta de impacto espacial verifica Bloqueo, COMBAT-002, ventanas y cancelaciones aprobadas sin crear reglas nuevas.
5. Se conserva sweep-and-prune determinista. El benchmark de producción no bloquea el cierre funcional y queda como trabajo de rendimiento posterior; no se cambia el algoritmo sin mediciones reproducibles.
6. El estado de partida compartido usa SQLite transaccional con pruebas de reapertura, aislamiento de ranuras, importación JSON y conflicto de revisiones. Las escrituras JSON restantes conservan su propia cobertura y contrato.
7. CI de PR y CI post-merge pasan.

## Decisión de alcance

Esta rama puede corregir integración, validación, documentación y pruebas que no requieran inventar datos. No puede certificar trayectorias de animación que no existen en el repositorio ni decidir consecuencias de choque entre armas que aún no han sido aprobadas. Esos puntos se presentan como bloqueos explícitos, no como funcionalidades terminadas.

## Addendum de corrección — 13 de diciembre de 2026

Los barridos arma-cuerpo (incluida la ruta de zonas anatómicas nombradas) ahora calculan el presupuesto de subdivisiones considerando también el movimiento del defensor. Antes, un arma inmóvil frente a un defensor que cruzara rápidamente su volumen podía evaluarse solo en los extremos del tick y perder el contacto intermedio. Las pruebas `Weapon_to_body_sweep_samples_fast_defender_motion_against_stationary_weapon` y `Named_body_sweep_samples_fast_defender_motion_against_stationary_weapon` cubren tanto la ruta geométrica genérica como la ruta de zonas anatómicas nombradas y confirma que los extremos por separado no intersectan, mientras que el barrido sí detecta el contacto. El cambio conserva la aritmética decimal y el límite explícito de 256 subdivisiones.


## Addendum de persistencia JSON — 13 de diciembre de 2026

Se extrajo únicamente la primitiva de escritura/reemplazo atómico a `AtomicJsonFileWriter` y se reutiliza desde los repositorios de personajes, progresión Nemesis y estado temporal compartido. El almacén temporal conserva explícitamente `flushToDisk: true`; los otros dos conservan la semántica anterior de escritura UTF-8 sin BOM y reemplazo atómico sin solicitar flush durable. No se unificaron modelos serializados, versiones de esquema, locks, políticas de concurrencia ni transacciones: sus contratos siguen siendo diferentes.


## Addendum de cierre de tracks y choques — 13 de diciembre de 2026

La PR #71 añadió el asset de movimiento lógico de espada larga para las 32 acciones: 1.354 keyframes exactos a 60 Hz, con vectores authored de orientación y validación de cobertura. El runtime no interpola ni extrapola poses. El asset representa poses lógicas de arma y no animación esquelética visual.

La resolución de choques de PR #71 clasifica evidencia geométrica según zonas de hoja, velocidad de cierre y permiso explícito de continuación. No crea daño, impulso, cancelación, desarme ni estado persistente de bind.

La PR de integración de fase 3 añade una prueba de runtime que registra dos combatientes, programa dos acciones ofensivas activas, carga tracks exactos para ambas armas y resuelve el contacto a través de `HeadlessCombatRuntime.ResolveWeaponClashesAtCurrentInstant`. Esto cubre la conexión entre scheduler, snapshots espaciales, tracks, detector y resolver; las pruebas unitarias anteriores siguen cubriendo las reglas de clasificación.

## Pendientes que no bloquean el cierre de esta fase

- Interpolación angular continua o submuestras intra-tick: requiere datos authored y una necesidad demostrada por una técnica concreta.
- Variantes de tracks para movimientos condicionales: el schema actual admite un track por acción; no se infieren ramas.
- Bind persistente, control de combatientes, cancelación por choque, impulso, durabilidad, desarme y lesiones: requieren reglas de diseño aprobadas y quedan fuera del contrato actual.
- Perfiles anatómicos para cada especie: requieren geometría authored por especie.
- Benchmarks reproducibles de broad phase: tarea de rendimiento posterior.
- Matriz combinatoria exhaustiva de choques simultáneos: no es requisito para validar el camino runtime mínimo.
