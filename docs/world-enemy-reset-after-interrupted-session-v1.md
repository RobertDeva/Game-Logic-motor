# Decisión de diseño — reinicio de enemigos tras una sesión interrumpida

**Estado:** decisión de diseño aprobada para Mythical Exodus.  
**Alcance actual:** especificación conceptual; todavía no existe una simulación persistente del mundo que pueda implementar esta regla.  
**Ámbito de trabajo:** documentada en la PR #96 como regla futura, sin afirmar que el mundo o la restauración espacial estén implementados.

## 1. Regla principal

Cuando una sesión termina de forma inesperada mientras el jugador participa en un combate —por desconexión, cierre del juego, caída del proceso o cualquier otra interrupción—, el combate se considera perdido y no se reanuda.

Al iniciar una nueva sesión, el juego carga el último estado seguro confirmado. Los enemigos que formaban parte de los encuentros interrumpidos vuelven a la posición que ocupaban inmediatamente antes de que comenzara cada encuentro.

Esta restauración de posición es una consecuencia de descartar el encuentro interrumpido; no es una recuperación de la batalla ni una continuación de su estado.

## 2. Qué se descarta y qué se conserva

### Se descarta con el encuentro interrumpido

- La posición y el desplazamiento temporal de los enemigos participantes durante ese encuentro.
- El daño y los cambios temporales de vitalidad o postura que no hayan sido confirmados en un estado seguro.
- Las fases, acciones, intenciones, objetivos y decisiones de IA propias de esa ejecución.
- Los temporizadores, ticks, colisiones, contactos, eventos pendientes y demás datos transitorios del encuentro.
- Cualquier mutación provisional del jugador o del mundo que pertenezca a la transacción no confirmada del encuentro.

### Se conserva

- El último snapshot seguro confirmado antes de comenzar el encuentro.
- El estado persistente del mundo que ya estuviera confirmado antes del encuentro, incluidas las posiciones y condiciones previas de los enemigos.
- Las consecuencias de combates anteriores que ya se hubieran resuelto y confirmado correctamente.
- El progreso del jugador y del mundo que pertenezca a snapshots seguros anteriores.

## 3. Alcance de la restauración espacial

La regla no significa reiniciar a todos los enemigos del mundo cada vez que se abre una sesión.

Solo se revierten los cambios temporales de los enemigos que participaron en encuentros interrumpidos. Los demás actores del mundo conservan el estado persistente que corresponda al último snapshot seguro.

La posición de referencia será la posición del enemigo al comenzar el encuentro, no una posición arbitraria, un punto de aparición global ni una posición calculada a partir del jugador al reiniciar.

Si un enemigo ya había sido derrotado, desplazado o modificado de forma persistente antes de ese encuentro, ese estado previo debe mantenerse. La interrupción únicamente revierte las mutaciones no confirmadas que se produjeron después del límite seguro.

## 4. Relación con el guardado

El guardado protege el progreso confirmado del jugador y del mundo; no almacena el progreso de una batalla en curso.

Por tanto:

1. Antes del encuentro existe un estado seguro confirmado.
2. Durante el encuentro, las mutaciones de combate permanecen como estado transitorio y no sustituyen el snapshot seguro.
3. Si el encuentro se interrumpe, se descarta su estado transitorio.
4. La nueva sesión parte del snapshot seguro anterior; los enemigos implicados aparecen en sus posiciones previas al encuentro.
5. Si el encuentro termina normalmente, el host resuelve sus consecuencias y solo entonces puede confirmar el nuevo estado persistente en un límite seguro.

Los registros operativos o diagnósticos podrán conservar información para investigar errores, pero nunca podrán utilizarse para reconstruir, reanudar o restaurar la ejecución del encuentro.

## 5. Relación con la persistencia futura del mundo

El mundo persistente de Mythical Exodus todavía no está desarrollado. En consecuencia, esta decisión define el comportamiento esperado, pero no presupone que ya existan:

- un repositorio persistente de posiciones de enemigos;
- snapshots espaciales del mundo;
- identificadores y límites persistentes de encuentros;
- un sistema de streaming, regiones o chunks capaz de restaurar actores;
- un registro de consecuencias definitivas de encuentros.

Cuando se diseñe ese sistema, deberá ofrecer una frontera clara entre el estado persistente del mundo y el estado temporal de cada encuentro. Como mínimo, tendrá que poder identificar qué enemigos pertenecían a un encuentro y conservar su posición de referencia al inicio de este, o garantizar el mismo resultado mediante una transacción/snapshot del mundo anterior al encuentro.

No se debe implementar ahora una simulación ficticia de estas capacidades ni añadir datos de posición de enemigos al guardado del jugador solo para anticipar un mundo que todavía no existe.

## 6. Consecuencias definitivas de un combate resuelto

La regla de reinicio no debe deshacer consecuencias de encuentros que sí terminaron y cuyos resultados fueron confirmados en un estado seguro.

En el futuro, el propietario del mundo decidirá qué efectos de un combate resuelto son persistentes —por ejemplo, muerte o derrota definitiva de un enemigo, botín obtenido, cambios de reputación o memoria de una némesis— y los confirmará como estado del mundo. Esos datos no son estado de ejecución de combate y no deben confundirse con él.

Los detalles concretos de esas consecuencias quedan pendientes del diseño del mundo y de sus sistemas de persistencia.

## 7. Restricciones de implementación

- No reanudar encuentros interrumpidos.
- No cargar checkpoints de combate como estado ejecutable.
- No guardar posiciones temporales de enemigos como parte de un snapshot recuperable de combate.
- No reiniciar indiscriminadamente a todos los enemigos al abrir una sesión.
- No sobrescribir consecuencias persistentes de encuentros completados.
- No añadir todavía un sistema de persistencia espacial que dependa de un mundo aún no diseñado.
- Cuando se implemente el mundo, probar tanto la reversión de un encuentro interrumpido como la conservación de estados confirmados anteriores.

## 8. Estado de la decisión

Esta especificación complementa la política SAVE-01 y establece una regla de diseño para el futuro sistema de mundo. No representa una funcionalidad implementada ni cambia por sí sola el comportamiento actual del runtime.

La arquitectura de guardado debe evitar cualquier contrato que obligue a persistir o rehidratar el estado de ejecución de un encuentro. Los codecs exploratorios de estado temporal de combatientes o de ledger de impactos no deben interpretarse como autorización para incluir esas secciones en el snapshot recuperable del jugador. Su destino deberá revisarse conforme a esta separación antes de conectarlos a la ruta de producción de `.sav`.
