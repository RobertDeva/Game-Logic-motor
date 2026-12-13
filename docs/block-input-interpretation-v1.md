# Interpretación de la entrada Block — implementación v1

**Estado:** unidad ejecutable en la rama `feature/block-input-interpretation`; pendiente de CI y revisión antes de integrarse en `main`.
**Ámbito:** entrada única `Block`, inicio/mantenimiento de su acción y selección de respuesta al instante del impacto.
**Frecuencia:** ticks enteros del reloj lógico; el host mantiene la frecuencia aprobada de 60 Hz.
**Autoridad funcional:** COMBAT-002, COMBAT-004, COMBAT-005 y COMBAT-009, junto con `docs/shared-defensive-combat-runtime-v1.md`.

## Principio: acción válida no significa respuesta eficaz

La entrada `Block` permite iniciar y mantener la acción defensiva. La validez de esa acción no depende de qué ataque esté llegando ni de si el equipo permite detenerlo.

La compatibilidad se evalúa por separado, en el instante del impacto. Por tanto:
- el personaje puede iniciar la animación de bloqueo ante cualquier ataque;
- el bloqueo solo detiene el impacto si ya alcanzó su fase activa, se mantiene la entrada y la matriz/equipo permiten esa respuesta;
- si la respuesta no es compatible, el ataque impacta normalmente aunque la acción de bloqueo haya sido válida y su animación esté ejecutándose.

No existe un comando `Deflect`. Bloqueo normal y perfecto son resultados distintos de la misma entrada `Block`.

## Contratos

`CombatBlockInputFrame` separa:
- `PressedThisTick`: flanco de activación de la entrada en el tick actual;
- `IsHeld`: estado sostenido de la entrada en el tick actual.

`CombatBlockInputInterpreter` genera `CombatBlockInputIntent`. Solo determina si se solicitó iniciar la acción, si la entrada sigue mantenida y si el flanco de activación ocurrió dentro de la ventana perfecta. No recibe ataque ni equipo.

`CombatPerfectBlockWindow` expresa una ventana específica de ataque mediante ticks inicial y final inclusivos. No usa reloj de pared ni tiempo flotante.

`CombatDefenseResponseResolver` recibe el intent, el estado de la acción en el instante del impacto, la definición del ataque y el equipo. Selecciona la respuesta efectiva sin invalidar la acción original.

## Resolución temporal y de impacto

1. Al producirse el flanco de activación, se solicita iniciar la acción `Block`. Mantener la entrada conserva la solicitud de bloqueo.
2. Si la activación ocurrió dentro de la ventana perfecta, el intent conserva esa condición. Mantener la entrada a través de la ventana sin un nuevo flanco no crea una activación perfecta.
3. Fuera de la ventana perfecta, la acción puede convertirse en bloqueo normal si la entrada sigue mantenida y el scheduler confirma que la acción alcanzó su fase activa antes del impacto.
4. Si la animación/acción todavía está en startup cuando ocurre el impacto, no existe bloqueo efectivo.
5. En el impacto, el resolver comprueba la matriz de respuesta y el equipo:
   - bloqueo normal compatible: devuelve `NormalBlock`;
   - bloqueo perfecto compatible: devuelve `PerfectBlock`;
   - respuesta incompatible: devuelve `None`, sin invalidar ni cancelar retroactivamente la acción `Block`.

La transición de startup a active se determina por el ciclo de vida/scheduler de acciones; no se deduce de que la animación visual haya comenzado. El estado lógico de fase debe ser autoritativo.

## Equipo y matriz

- Una estocada sin escudo no admite bloqueo normal. El comando `Block` sigue siendo válido y puede ejecutarse, pero el impacto no se detiene.
- Una estocada con escudo puede ser detenida por bloqueo normal si la acción ya está activa.
- El bloqueo perfecto contra estocadas no exige escudo.
- Barridos, agarres y ataques de área siguen sin admitir bloqueo según COMBAT-002/COMBAT-004.
- El bloqueo perfecto sigue limitado a tajos y estocadas, y exige activación precisa en su ventana.

La matriz y la compatibilidad de equipo se aplican en el resolver de respuesta/impacto, nunca en la aceptación del comando.

## Límites deliberados

Esta unidad no:
- implementa todavía el scheduler que determina los ticks exactos de startup/active/recovery;
- detecta contactos ni intersecciones físicas;
- valida por sí sola el ciclo de vida completo/cancelación de otras acciones;
- calcula daño, Postura, resonancia ni distribución 10/90;
- inicia contraataques;
- decide animaciones;
- reemplaza a `CombatImpactResolutionCoordinator`.

Cuando el resolver devuelve `None`, el coordinador de impactos procesa el ataque como impacto no bloqueado. Cuando devuelve una respuesta compatible, el coordinador existente aplica las reglas de COMBAT-002.

## Cobertura automatizada añadida

Las pruebas verifican:
- activación dentro de ventana perfecta;
- mantenimiento sin activación nueva;
- activación fuera de ventana con acción activa antes del impacto;
- startup no completado antes del impacto;
- bloqueo normal sin escudo contra estocada: acción válida, impacto no bloqueado;
- bloqueo normal contra estocada con escudo;
- bloqueo perfecto contra estocada sin escudo;
- acción Block válida aunque el ataque no admita respuesta de bloqueo.

## Trabajo restante del runtime compartido

1. Integrar el intent con el ciclo de vida de acciones y el scheduler de combate.
2. Hacer que el scheduler suministre la fase lógica de la acción al resolver la respuesta al impacto.
3. Conectar el resultado con `CombatImpactResolutionCoordinator`, conservando sus validaciones y consecuencias existentes.
4. Implementar contratos neutrales para trayectorias, volúmenes y evaluación geométrica de esquiva/salto.
5. Implementar compromiso, cancelaciones y concurrencia de acciones conforme a COMBAT-003 y COMBAT-005.
6. Implementar empuje de bloqueo normal durante salto conforme a COMBAT-006.
7. Implementar oportunidades contextuales de contraataque desde pasivas desbloqueadas.
8. Añadir pruebas integrales deterministas del flujo completo a 60 Hz.

Esta unidad no significa que el runtime defensivo completo esté implementado.
