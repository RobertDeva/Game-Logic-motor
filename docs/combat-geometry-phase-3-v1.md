# Geometría autoritativa de combate — fase 3 (fundación)

**Estado:** fundación geométrica propuesta para integración; no equivale todavía a combate espacial completo.

## Objetivo

Proporcionar primitivas y consultas deterministas para comprobar intersecciones y contactos geométricos desde la lógica C#. El resultado no depende de motores físicos, animaciones, reloj de pared ni coma flotante binaria.

## Primitivas

- **Esfera:** centro y radio.
- **Cápsula:** segmento entre dos extremos y radio. Un segmento de longitud cero es válido y equivale geométricamente a una esfera.

Las dimensiones deben proceder de contenido explícito. No se asignan tamaños por defecto a combatientes, armas o técnicas.

## Consultas

`CombatGeometryQuery.Intersects` soporta esfera-esfera, esfera-cápsula y cápsula-cápsula. El contacto tangencial cuenta como intersección. Las distancias se comparan al cuadrado para evitar raíces cuadradas.

`SweptSphereIntersects` representa el volumen barrido por una esfera que se desplaza linealmente como una cápsula entre las posiciones inicial y final. Esto detecta contacto intermedio que una consulta puntual al final del tick podría omitir.

Todos los cálculos usan `decimal`. Las entradas geométricas están en coordenadas de mundo; la transformación de perfiles locales, la rotación de hitboxes y la composición de formas todavía no están definidas.

## Límites deliberados

- No hay dimensiones predeterminadas de cuerpo, armas, escudos ni hitboxes.
- No hay perfil de colisión de combatiente registrado automáticamente.
- No hay barrido de cápsulas móviles ni resolución de penetración.
- No hay broad-phase espacial, particionado, obstáculos, suelo ni navegación.
- No se conecta aún una intersección a `ScheduledCombatImpactRequest`: la geometría debe producir candidatos que luego pasen las validaciones de acción y el coordinador de impactos existentes.
- No se implementan todavía Dodge/Jump espacial ni COMBAT-006.
- No se altera COMBAT-002, defensa, ventanas temporales ni cancelaciones.

## Próxima integración necesaria

1. Definir perfiles geométricos explícitos para cuerpos y formas ofensivas.
2. Definir cómo se transforman perfiles locales con posición y orientación.
3. Definir reglas de barrido para cada tipo de movimiento/ataque, incluidos cambios de orientación.
4. Conectar los candidatos geométricos con el validador de acciones y el coordinador central de impactos.
5. Añadir geometría de obstáculos y reglas de desplazamiento antes de habilitar colisiones de movimiento.

No se debe inventar ningún parámetro para completar esos pasos.
