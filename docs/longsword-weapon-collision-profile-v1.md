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

## Selección por movimiento

`CombatWeaponCollisionProfile.ForMovement` filtra los componentes usando el `collisionProfile` existente en cada movimiento:

| Perfil | Componentes |
|---|---|
| `blade` | blade |
| `tip` | point |
| `weapon`, `weapon-tip`, `weapon-control`, `blade-weapon` | blade, point, guard, pommel |
| `blade-tip`, `blade-or-tip` | blade, point |
| `guard-blade` | blade, guard |
| `pommel` | pommel |
| `body-control` | No es geometría de arma; requiere un perfil corporal/control separado |

Un perfil desconocido falla explícitamente. La selección de formas no determina por sí sola daño, Postura, desvío o control. Los perfiles amplios de arma permiten detectar contacto físico, pero no implican automáticamente daño corporal.

## Poses temporales y barrido

`CombatWeaponPoseTrack` contiene muestras explícitas y ordenadas para ticks concretos, vinculadas al `ActionId`. El runtime requiere poses exactas para ambos extremos del tick. No interpola ni extrapola keyframes ni utiliza una pose predeterminada.

`CombatSpatialSimulation` conserva el snapshot anterior y el actual del portador y del objetivo. Si un adaptador ejecuta `SetState`, el historial se reinicia para que un teletransporte no se interprete como un movimiento barrido.

Cuando cualquier extremo de las formas del arma se desplaza más de 0,08 m, el detector comprueba cuatro subintervalos deterministas entre los dos snapshots. Interpola los extremos geométricos entre poses ya authored; no interpola ángulos ni inventa la curva de movimiento.

`AdvanceAndProcessWeaponGeometryScheduled` avanza reloj, movimiento raíz y scheduler; valida la identidad de acción; obtiene ambas poses; transforma el arma con los snapshots espaciales; detecta el barrido; y solo entonces entrega el impacto al coordinador central. Una pose ausente o la falta de contacto hace fallar la solicitud de forma cerrada.

## Un impacto por objetivo y acción

`CombatWeaponImpactLedger` registra el par `(ActionInstanceId, TargetId)` tras una resolución exitosa. Rechaza un segundo impacto contra el mismo objetivo durante esa instancia de acción y elimina las entradas cuando la acción deja de estar activa. La identidad usa la instancia de ejecución, no solo el identificador reutilizable del movimiento.

## Límites pendientes

- La especificación describe las trayectorias de los 32 movimientos, pero no aporta keyframes tridimensionales numéricos por tick. Deben authored/exportarse desde el contenido de animación y no se inventan en el motor.
- La validación de ángulo del filo (±65°), velocidad mínima de corte (2,0 m/s), velocidad de daño base (3,0 m/s), alineación de estocada (±18°) y velocidad mínima de punta (1,5 m/s) aún no está integrada en el resolvedor de impacto.
- Falta el rearme de contacto no dañino tras separación de 0,08 m; el límite de un impacto por objetivo/acción sí está aplicado.
- No hay interpolación angular continua ni un solver exacto de barrido de cápsulas.
- No hay perfiles de cuerpo para cada especie/enemigo, colisiones con entorno, suelo, paredes ni arma contra arma.
- Los perfiles `body-control` no están implementados como geometría corporal.
- No se modifica COMBAT-002, daño global, reglas de Bloqueo ni Postura.

La geometría detecta contactos físicos básicos de forma determinista. No certifica todavía la validez marcial completa del corte o la estocada; eso depende de las reglas de contacto pendientes y de las trayectorias authored.


## Addendum de implementación — 13 de diciembre de 2026

La sección de límites anterior refleja el estado de una fase previa y queda corregida por este addendum:

- `CombatWeaponExecutionQualityValidator` ya implementa los umbrales de corte (±65°, 2,0 m/s mínimo, multiplicador 0,65 entre 2,0 y 3,0 m/s; 1,0 desde 3,0 m/s) y estocada (±18°, 1,5 m/s mínimo). Puede consumir la velocidad relativa de los puntos de contacto.
- `CombatContactRearmTracker` ya rearma tras una separación superficial de 0,08 m; el `CombatWeaponImpactLedger` conserva por separado la regla de un impacto resuelto por objetivo e instancia de acción.
- El detector arma-contra-arma ya existe y produce evidencia geométrica y cinemática. No decide transferencia de fuerza, desvío, bind, interrupción ni daño.
- El runtime headless ya dispone de rutas programadas de contacto geométrico de arma contra cuerpo y de detección de choques entre armas.

Siguen pendientes las trayectorias tridimensionales authored de los 32 movimientos, los vectores de orientación específicos por movimiento, la interpolación angular continua entre muestras y los perfiles corporales de cada especie. No se consideran completados por la existencia de los detectores.
