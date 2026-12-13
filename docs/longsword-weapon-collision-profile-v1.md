# Perfiles de colisión por movimiento — espada larga v1

Los 32 movimientos de `longsword.v1.json` ya declaran un `collisionProfile`. El runtime no debe usar siempre las cuatro partes del arma: debe seleccionar solo las formas compatibles con ese perfil.

## Correspondencia implementada

| Perfil de contenido | Componentes del arma |
|---|---|
| `blade` | blade |
| `tip` | point |
| `weapon`, `weapon-tip`, `weapon-control`, `blade-weapon` | blade, point, guard, pommel |
| `blade-tip`, `blade-or-tip` | blade, point |
| `guard-blade` | guard, blade |
| `pommel` | pommel |
| `body-control` | No es un perfil de arma; requiere geometría corporal/control específica |

La selección se realiza mediante `CombatWeaponCollisionProfile.ForMovement(geometry, movement)`. Los perfiles no reconocidos fallan explícitamente; no se convierten silenciosamente en la geometría completa.

## Alcance y cautela

Esta tabla selecciona componentes físicos, no decide por sí sola si un contacto produce Vitalidad, Postura, desvío, control o interrupción. Esos resultados siguen dependiendo del tipo de movimiento, la geometría de contacto, el estado del objetivo y las reglas de resolución.

`body-control` queda fuera de la ruta de geometría del arma. No se le asignan cápsulas corporales inventadas. Del mismo modo, los perfiles `weapon` y `weapon-control` permiten detectar contacto con componentes del arma, pero no implican automáticamente daño corporal.

Las técnicas contextuales con variantes cerradas deben elegir la variante y su perfil antes de crear la solicitud de impacto; no se permite deformar o ampliar la geometría para perseguir el objetivo.
