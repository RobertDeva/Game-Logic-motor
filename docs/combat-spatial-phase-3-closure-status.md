# Cierre técnico de combate espacial — estado verificable

**Fecha de revisión:** 13 de diciembre de 2026  
**Base:** merge de PR #68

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
| Trayectorias completas de 32 movimientos | No completadas | El catálogo no contiene keyframes 3D por tick ni todos los vectores de filo/eje de estocada. Deben proceder del autor de animación/arte. |
| Interpolación angular continua | No implementada | El barrido interpola extremos geométricos entre muestras; no reconstruye una curva angular no suministrada. |
| Consecuencias físicas del choque entre armas | No especificadas | Sin reglas aprobadas para transferencia de fuerza, desvío, bind, interrupción o cancelación. |
| Perfiles corporales por especie | No completos | El motor admite mapas explícitos; faltan datos anatómicos authored para las especies. |
| Perfilado de producción broad phase | No medido en esta revisión | Hay objetivos de encuentro, pero no resultados reproducibles de benchmarks ejecutados aquí. |
| Pruebas de integración | Parcialmente cubiertas | Hay pruebas de runtime, geometría, bloqueo normal/perfecto, ledger, rearme y detectores; faltan escenarios integrados de colisiones simultáneas y secuencias completas de defensa/COMBAT-002 con contacto espacial real. |
| Persistencia JSON | Escritura atómica común extraída | `AtomicJsonFileWriter` centraliza reemplazo mediante temporal en el mismo directorio; conserva `flushToDisk` en el almacén temporal. Modelos, esquemas y límites transaccionales siguen separados. No añade coordinación entre procesos ni transacción por lotes. |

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
2. Los barridos no pierden contactos bajo rotaciones rápidas: las muestras temporales tienen una cota angular documentada y los casos límite se prueban determinísticamente.
3. Se prueban impactos espaciales simultáneos, múltiples zonas, movimiento de ambos combatientes, persistencia/rearme y duplicados.
4. La ruta de impacto espacial verifica Bloqueo, COMBAT-002, ventanas y cancelaciones aprobadas sin crear reglas nuevas.
5. Se publican mediciones reproducibles de broad phase para tamaños representativos y se conserva sweep-and-prune salvo que datos reales justifiquen cambiarlo.
6. Cualquier extracción de persistencia conserva pruebas de atomicidad, recuperación ante fallo y compatibilidad de esquema.
7. CI de PR y CI post-merge pasan.

## Decisión de alcance

Esta rama puede corregir integración, validación, documentación y pruebas que no requieran inventar datos. No puede certificar trayectorias de animación que no existen en el repositorio ni decidir consecuencias de choque entre armas que aún no han sido aprobadas. Esos puntos se presentan como bloqueos explícitos, no como funcionalidades terminadas.

## Addendum de corrección — 13 de diciembre de 2026

Los barridos arma-cuerpo (incluida la ruta de zonas anatómicas nombradas) ahora calculan el presupuesto de subdivisiones considerando también el movimiento del defensor. Antes, un arma inmóvil frente a un defensor que cruzara rápidamente su volumen podía evaluarse solo en los extremos del tick y perder el contacto intermedio. Las pruebas `Weapon_to_body_sweep_samples_fast_defender_motion_against_stationary_weapon` y `Named_body_sweep_samples_fast_defender_motion_against_stationary_weapon` cubren tanto la ruta geométrica genérica como la ruta de zonas anatómicas nombradas y confirma que los extremos por separado no intersectan, mientras que el barrido sí detecta el contacto. El cambio conserva la aritmética decimal y el límite explícito de 256 subdivisiones.


## Addendum de persistencia — 13 de diciembre de 2026

Se extrajo únicamente la primitiva de escritura/reemplazo atómico a `AtomicJsonFileWriter` y se reutiliza desde los repositorios de personajes, progresión Nemesis y estado temporal compartido. El almacén temporal conserva explícitamente `flushToDisk: true`; los otros dos conservan la semántica anterior de escritura UTF-8 sin BOM y reemplazo atómico sin solicitar flush durable. No se unificaron modelos serializados, versiones de esquema, locks, políticas de concurrencia ni transacciones: sus contratos siguen siendo diferentes.
