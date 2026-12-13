# Geometría de colisión de espada larga — v1

**Fuente de medidas y reglas:** `content/weapon-arts/longsword.v1.json` y especificación técnica v3.0 del arte de espada larga.

## Geometría de referencia

El catálogo carga un `WeaponGeometryDefinition` inmutable, con unidades explícitas:

- Longitud total: 1,25 m.
- Hoja: 0,95 m.
- Empuñadura: 0,25 m.
- Ancho de guarda: 0,12 m.
- Radio de barrido de hoja: 0,018 m.
- Radio de punta: 0,025 m.
- Radio de guarda: 0,025 m.
- Radio de pomo: 0,035 m.
- Subpasos por tick: 4.
- Umbral de subpasos: 0,08 m.

## Marcos locales y transformación

El origen del arma está en el centro de la guarda. En el marco del arma, +X es derecha, +Y arriba y +Z hacia la punta; la empuñadura se extiende hacia -Z.

`CombatWeaponPose` expresa la pose tridimensional del arma relativa al marco vertical del portador. Sus tres ejes deben ser unitarios, ortogonales y dextrógiros. La conversión al mundo usa la posición y orientación planar autoritativas del combatiente. No se infiere la pose desde el Animator ni se deduce una trayectoria.

## Componentes físicos

- **blade:** cápsula desde la guarda hasta la punta, radio 0,018 m.
- **point:** esfera en la punta, radio 0,025 m.
- **guard:** cápsula transversal de 0,12 m, radio 0,025 m.
- **pommel:** esfera a 0,25 m detrás de la guarda, radio 0,035 m.

No se genera volumen para el cuerpo de la empuñadura: el documento no especifica su radio. La longitud total se conserva como referencia, pero no se usa para ampliar formas.

## Selección de geometría: estado actual y separación pendiente

**Corrección arquitectónica:** el arte marcial no debe decidir qué superficie del arma impacta ni qué zona corporal recibe el contacto. El movimiento define la ejecución del atacante y la respuesta del defensor. Las superficies y zonas reales se determinan después, mediante la simulación y detección de colisiones.

La implementación actual todavía contiene un acoplamiento heredado: `WeaponArtMovement.CollisionProfile` y `CombatWeaponCollisionProfile.ForMovement` filtran componentes físicos a partir de metadatos del movimiento. Esa relación no debe considerarse parte del diseño final ni una verdad sobre el contacto. Debe retirarse en una refactorización posterior, trasladando cualquier configuración de geometría a contenido independiente del arte marcial.

Mientras ese acoplamiento exista, esta tabla describe únicamente el comportamiento técnico heredado del código; no define la arquitectura aprobada:

| Perfil | Componentes |
|---|---|
| `blade` | blade |
| `tip` | point |
| `weapon`, `weapon-tip`, `weapon-control`, `blade-weapon` | blade, point, guard, pommel |
| `blade-tip`, `blade-or-tip` | blade, point |
| `guard-blade` | blade, guard |
| `pommel` | pommel |
| `body-control` | No es geometría de arma; requiere un perfil corporal/control separado |

Un perfil desconocido falla explícitamente. La selección heredada de formas no determina por sí sola daño, Postura, desvío o control. No debe usarse para decidir anticipadamente la zona de impacto. El detector debe evaluar las formas físicas que realmente se mueven y devolver los contactos observados.

## Poses temporales y barrido

`CombatWeaponPoseTrack` contiene muestras explícitas y ordenadas para ticks concretos, vinculadas al `ActionId`. El runtime requiere poses exactas para ambos extremos del tick. No interpola ni extrapola keyframes ni utiliza una pose predeterminada.

`CombatSpatialSimulation` conserva el snapshot anterior y el actual del portador y del objetivo. Si un adaptador ejecuta `SetState`, el historial se reinicia para que un teletransporte no se interprete como un movimiento barrido.

Cuando cualquier extremo de las formas del arma se desplaza más de 0,08 m, el detector comprueba cuatro subintervalos deterministas entre los dos snapshots. Interpola los extremos geométricos entre poses ya authored; no interpola ángulos ni inventa la curva de movimiento.

`AdvanceAndProcessWeaponGeometryScheduled` avanza reloj, movimiento raíz y scheduler; valida la identidad de acción; obtiene ambas poses; transforma el arma con los snapshots espaciales; detecta el barrido; y solo entonces entrega el impacto al coordinador central. Una pose ausente o la falta de contacto hace fallar la solicitud de forma cerrada.

## Un impacto por objetivo y acción

`CombatWeaponImpactLedger` registra el par `(ActionInstanceId, TargetId)` tras una resolución exitosa. Rechaza un segundo impacto contra el mismo objetivo durante esa instancia de acción y elimina las entradas cuando la acción deja de estar activa. La identidad usa la instancia de ejecución, no solo el identificador reutilizable del movimiento.

## Separación funcional aprobada

La secuencia correcta del sistema es:

1. **Arte marcial / ejecución:** determina el movimiento del atacante, su trayectoria y orientación, ventanas de ejecución, desplazamiento y comportamiento defensivo. No determina la superficie final de contacto ni la zona corporal impactada.
2. **Simulación espacial:** ejecuta los movimientos y actualiza los estados espaciales autoritativos de los combatientes y sus armas.
3. **Detección de colisiones:** después de ejecutar el movimiento, compara las geometrías físicas y determina qué componentes entraron realmente en contacto y qué formas del objetivo fueron alcanzadas. Los contactos con arma, cuerpo o entorno se resuelven aquí, según los perfiles físicos disponibles.
4. **Resolución del impacto:** recibe los contactos confirmados y determina sus consecuencias mediante las reglas centrales de daño, defensa y Postura. Un movimiento no produce daño solo por haber tenido una ventana activa.

Los datos de ejecución pueden permitir validar la calidad física de un corte o una estocada —por ejemplo, orientación del filo, velocidad de la hoja, eje y velocidad de la punta— sin conocer de antemano la superficie o zona corporal que terminará tocando. La colisión posterior determina si hubo contacto y dónde ocurrió. La validación de ejecución y la detección de contacto son evaluaciones distintas y ambas deben ser satisfechas cuando corresponda.

No se deben introducir zonas corporales ni superficies de impacto como requisitos de entrada del arte marcial. Tampoco se deben usar `targetSectors` como resultado de colisión: si se conservan, representan intención/objetivo táctico authored, nunca el lugar real del impacto.

## Límites pendientes

- La especificación describe las trayectorias de los 32 movimientos, pero no aporta keyframes tridimensionales numéricos por tick. Deben authored/exportarse desde el contenido de animación y no se inventan en el motor.
- La validación de ejecución de corte (orientación del filo ±65°, velocidad mínima 2,0 m/s y velocidad de daño base 3,0 m/s) y estocada (alineación del eje ±18° y velocidad mínima de punta 1,5 m/s) aún no está implementada. Debe calcularse desde muestras de ejecución, independientemente de las zonas/superficies que se detecten después.
- Falta el rearme de contacto no dañino tras separación de 0,08 m; el límite de un impacto por objetivo/acción sí está aplicado.
- No hay interpolación angular continua ni un solver exacto de barrido de cápsulas.
- No hay perfiles de cuerpo para cada especie/enemigo, colisiones con entorno, suelo, paredes ni arma contra arma.
- Los perfiles `body-control` no están implementados como geometría corporal.
- Debe eliminarse el acoplamiento heredado entre `WeaponArtMovement.CollisionProfile` y la selección de geometría; la selección de contactos debe surgir de las geometrías simuladas, no de una clasificación marcial anticipada.
- No se modifica COMBAT-002, daño global, reglas de Bloqueo ni Postura.

La geometría detecta contactos físicos básicos de forma determinista. No certifica todavía la validez de ejecución del corte o la estocada. La arquitectura aprobada separa esa validación de la detección posterior del contacto.
