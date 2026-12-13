# Fundamento temporal de acciones de combate — v1

**Estado:** modelo de línea temporal implementado en Domain e integrado con el scheduler de encuentro y el host headless mediante PR #39/#41. La integración de entradas, movimiento y geometría sigue pendiente.
**Frecuencia de Mythical Exodus:** 60 ticks lógicos por segundo.
**Primera fuente de contenido:** catálogo de espada larga v3.0.

## Objetivo

Representar de forma determinista el ciclo temporal de una acción sin depender de animaciones, GameObjects, reloj de pared ni un motor físico. La línea temporal es común a todas las disciplinas; cada repertorio aporta duración, ventanas activas y recuperación.

## Modelo temporal

Una definición contiene:

- Identificador estable de acción.
- Duración del movimiento, que contiene Startup y Active.
- Una o más ventanas activas de contacto.
- Duración de Recovery, posterior al movimiento.
- Ventanas explícitas de cancelación, si el contenido las declara.

El estado de ejecución distingue `Startup`, `Active`, `Recovery`, `Completed` y `Cancelled`.

La fase `Active` comienza en el tick inicial de la primera ventana activa y se mantiene hasta el final de la duración del movimiento. Esto permite que una acción con varias ventanas conserve una sola fase Active aunque existan intervalos sin hitbox entre ellas. `IsHitboxActive` se calcula independientemente y solo es verdadero dentro de una ventana activa declarada.

Recovery comienza al terminar la duración del movimiento y Completed al finalizar también la recuperación. Los intervalos son deterministas y se expresan en ticks enteros.

## Adaptación de espada larga

`CombatActionTimelineDefinition.FromWeaponArtMovement` adapta los datos ya aprobados de `WeaponArtMovement`:

- Usa `DurationTicks` y `RecoveryTicks` del contenido.
- Convierte los extremos normalizados de las ventanas activas a ticks mediante redondeo al tick más próximo, con midpoint away from zero.
- Trata los extremos discretos de cada ventana como inclusivos.
- No altera daño, presión de Postura, desplazamiento de raíz ni geometría.
- No inventa ventanas de cancelación. Si el contenido no declara ninguna, la acción no puede cancelarse mediante este modelo.

La conversión conserva la autoridad del catálogo. Los perfiles y valores no se rebalancean en esta fase.

## Cancelación

La línea temporal puede responder si una acción es cancelable en un tick y producir una instantánea cancelada. Solo se acepta si:

1. La fase en ese tick es Startup o Active.
2. El tick pertenece a una ventana de cancelación explícitamente declarada.

No se infieren ventanas universales ni se permite cancelar durante Recovery. Las ventanas concretas deben añadirse al contenido tras aprobación de diseño; COMBAT-005 continúa siendo la autoridad.

## Inmutabilidad y determinismo

- Las definiciones y ejecuciones son instantáneas inmutables.
- El avance temporal es monotónico.
- Una acción cancelada no puede seguir avanzando.
- El modelo no aplica movimiento, daño, presión de Postura, consumo de energía ni efectos.
- La detección de contacto y la generación de candidatos geométricos siguen siendo capas posteriores. El scheduler que coordina a varios combatientes ya está integrado.

## Cobertura de pruebas

Las pruebas cubren transición Startup/Active/Recovery/Completed, múltiples ventanas activas y huecos entre ellas, apertura de hitbox independiente de la fase, cancelación solo en ventanas explícitas, rechazo de cancelación en Recovery, avance monotónico y adaptación de perfiles de arma.

## Integraciones completadas y pendientes

Completado:
1. Integración de ejecuciones temporales con el scheduler por combatiente y encuentro.
2. Reglas de concurrencia, cola y cancelación del scheduler conforme a perfiles y ventanas explícitas.
3. Integración del scheduler con el reloj común del host headless y pruebas con dos instancias reales de `PlayerCharacter`.
4. Validación de impactos programados contra la propiedad de la acción, el rol/categoría y la ventana activa de hitbox.

Pendiente:
1. Conectar entradas de ataque y la unidad `Block` al scheduler y al flujo de resolución de impacto.
2. Generar candidatos de impacto mediante geometría real; la validación actual es temporal, no espacial.
3. Añadir movimiento raíz, posiciones/orientaciones autoritativas y consultas geométricas barridas, sin i-frames.
4. Ejecutar escenarios integrales de combate entre dos personajes.

Este documento describe el fundamento temporal de una acción. La integración temporal y el scheduler están implementados; el movimiento, las colisiones y el ciclo completo de combate no lo están.
