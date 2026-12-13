# Geometría física de espada larga — perfil v1

**Fuente de medidas:** `content/weapon-arts/longsword.v1.json`, arte de espada larga v3.0. No se introducen dimensiones nuevas.

## Datos incorporados al dominio

El catálogo JSON ahora carga un `WeaponGeometryDefinition` inmutable con unidades y las dimensiones necesarias para construir colisión: longitud total, hoja, empuñadura, ancho de guarda y radios de hoja, punta, guarda y pomo.

Valores cargados:
- Longitud total: 1,25 m.
- Hoja: 0,95 m.
- Empuñadura: 0,25 m.
- Ancho de guarda: 0,12 m.
- Radio de barrido de hoja: 0,018 m.
- Radio de punta: 0,025 m.
- Radio de guarda: 0,025 m.
- Radio de pomo: 0,035 m.

## Convención del marco local del arma

- Origen: centro de la guarda.
- +X: derecha del arma.
- +Y: arriba.
- +Z: hacia la punta.
- La empuñadura se extiende desde el origen hacia -Z.

La convención del marco local no es una pose del personaje. La pose de arma se entrega de forma explícita mediante `CombatWeaponPose`, con origen y tres ejes ortonormales dextrógiros. No se deriva de `CombatFacing`, ni se reconstruye con trigonometría.

## Partes de colisión

1. **blade:** cápsula desde el centro de guarda hasta la punta, con radio de barrido 0,018 m.
2. **point:** esfera en el extremo de la hoja, radio 0,025 m.
3. **guard:** cápsula transversal de 0,12 m, radio 0,025 m.
4. **pommel:** esfera a 0,25 m detrás del origen, radio 0,035 m.

La empuñadura no tiene volumen de colisión porque el documento no define su radio. No se inventa uno. La longitud total se conserva como dato de referencia, pero no se usa para extender ninguna forma más allá de los puntos expresamente definidos.

## Detección

`CombatWeaponGeometryContactDetector` compara cada parte nombrada del arma con las formas corporales del objetivo. Solo produce candidatos si la acción ofensiva tiene una hitbox activa y existe intersección real. Los resultados conservan el identificador de parte y el índice de forma objetivo, en orden determinista.

## Límite crítico: pose temporal

El arte de espada larga registra duración, desplazamiento de raíz, ventanas activas y sectores objetivo, pero no una trayectoria tridimensional de la hoja/punta/guarda/pomo por tick. Por tanto, `CombatWeaponPose` debe proceder de una fuente autoritativa externa que proporcione la pose real en el tick evaluado. El detector no inventa el arco de Oberhau, Unterhau, Zwerchhau, estocadas ni ninguna otra técnica.

Esta entrega no conecta una pose estática suministrada por el cliente con el runtime de impactos. La integración segura requiere primero un perfil de pose/transformación temporal autoritativo para cada movimiento; solo entonces puede el runtime obtener la pose del tick y resolver contactos sin aceptar poses obsoletas o arbitrarias.

## No incluido

- Radio o forma de la empuñadura.
- Trayectorias por tick de las 32 técnicas.
- Interpolación angular o swept capsules de la hoja.
- Clasificación de corte por filo, ángulo o velocidad.
- Colisiones de entorno, obstáculos o contacto arma-contra-arma.
- Cambio alguno a daño, postura, bloqueo o COMBAT-002.
