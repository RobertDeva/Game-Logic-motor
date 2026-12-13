# Geometría física de espada larga — perfil v1

**Fuente de medidas:** `content/weapon-arts/longsword.v1.json`, arte de espada larga v3.0. No se introducen dimensiones nuevas.

## Datos incorporados al dominio

El catálogo JSON carga un `WeaponGeometryDefinition` inmutable con unidades y las dimensiones necesarias para construir colisión:

- Longitud total: 1,25 m.
- Hoja: 0,95 m.
- Empuñadura: 0,25 m.
- Ancho de guarda: 0,12 m.
- Radio de barrido de hoja: 0,018 m.
- Radio de punta: 0,025 m.
- Radio de guarda: 0,025 m.
- Radio de pomo: 0,035 m.

## Convención local

El origen de `CombatWeaponPose` es relativo al marco vertical del combatiente. Sus ejes son una base ortonormal dextrógira; +X derecha, +Y arriba, +Z delante. La geometría del arma usa un marco propio: origen en el centro de la guarda, hoja hacia +Z y empuñadura hacia -Z.

La transformación a mundo aplica primero la orientación tridimensional local del arma y después la posición/orientación planar autoritativa del portador. No se deriva la pose de la guardia ni de la animación gráfica.

## Partes de colisión

1. **blade:** cápsula desde el centro de guarda hasta la punta, radio 0,018 m.
2. **point:** esfera en el extremo de la hoja, radio 0,025 m.
3. **guard:** cápsula transversal de 0,12 m, radio 0,025 m.
4. **pommel:** esfera a 0,25 m detrás del origen, radio 0,035 m.

La empuñadura no tiene volumen de colisión porque el documento no define su radio. No se inventa uno. La longitud total se conserva como dato de referencia.

## Pose temporal exacta

`CombatWeaponPoseTrack` contiene muestras discretas, explícitas y ordenadas por tick transcurrido, vinculadas a un `ActionId`. Se requieren muestras exactas para ambos extremos del tick: no hay interpolación ni extrapolación de keyframes ni pose por defecto. Los ticks sin cualquiera de las muestras no generan contacto.

`AdvanceAndProcessWeaponGeometryScheduled` avanza primero reloj, movimiento raíz y scheduler; valida la identidad de acción; busca las poses exactas de ambos extremos del tick; transforma cada pose con el snapshot espacial correspondiente del portador y del objetivo; y detecta el barrido antes de invocar el coordinador central. Una muestra ausente o una geometría sin intersección hace fallar la solicitud de forma cerrada. La defensa opcional sigue pasando por el mismo resolvedor de Bloqueo.

La geometría carga del JSON `substepsPerTick = 4` y `substepThresholdMeters = 0.08`. Si cualquier punto de las formas del arma se desplaza más de 0,08 m entre snapshots, el detector evalúa cuatro subintervalos deterministas, interpolando los extremos geométricos entre las dos poses ya authored. Los snapshots espaciales anterior y actual se conservan por tick; un `SetState` externo reinicia la referencia anterior para no convertir teletransportes en barridos.

## Límite de datos de movimiento

El arte v3.0 registra duración, desplazamiento de raíz, ventanas activas y sectores objetivo para los 32 movimientos, pero no una trayectoria tridimensional de hoja/punta/guarda/pomo por tick. Por ello, esta implementación proporciona el formato, la validación, la transformación y el recorrido de runtime, pero no inventa muestras para Oberhau, Unterhau, Zornhau, Krumphau, Zwerchhau, Schielhau, Scheitelhau, estocadas ni técnicas originales.

Hasta que se autoricen trayectorias exactas, el contenido no puede producir impactos con esta ruta de espada. Es preferible fallar cerrado a simular una trayectoria no documentada.

## No incluido

- Radio o forma de la empuñadura.
- Keyframes tridimensionales para los 32 movimientos.
- Interpolación angular continua o barrido matemáticamente exacto de cápsulas móviles; el barrido implementado es una aproximación determinista por subpasos.
- Clasificación de corte por filo, ángulo o velocidad.
- Colisiones de entorno, obstáculos o contacto arma-contra-arma.
- Cambio alguno a daño, postura, bloqueo o COMBAT-002.
