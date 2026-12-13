# Interpretación de la entrada Block — implementación v1

**Estado:** primera unidad ejecutable implementada en la rama `feature/block-input-interpretation`; pendiente de CI y revisión antes de integrarse en `main`.
**Ámbito:** interpretación temporal de la entrada defensiva única `Block`.
**Frecuencia:** ticks enteros del reloj lógico; el host mantiene la frecuencia aprobada de 60 Hz.
**Autoridad funcional:** COMBAT-002, COMBAT-004, COMBAT-005 y COMBAT-009, junto con `docs/shared-defensive-combat-runtime-v1.md`.

## Responsabilidad de esta unidad

`CombatBlockInputInterpreter` traduce el estado de entrada recibido durante un tick a una respuesta candidata de dominio:

- `None`: no hay bloqueo válido solicitado.
- `NormalBlock`: la entrada `Block` se mantiene y el contenido permite el bloqueo normal con el equipo disponible.
- `PerfectBlock`: se produjo el flanco de activación de `Block` en un tick incluido en la ventana perfecta del ataque, y la definición del ataque permite bloqueo perfecto.

No existe un comando `Deflect`. Bloqueo normal y perfecto son resultados distintos de la misma entrada.

## Contrato temporal

`CombatBlockInputFrame` separa dos datos que no deben confundirse:

- `PressedThisTick`: flanco de activación de la entrada en el tick actual.
- `IsHeld`: estado sostenido de la entrada en el tick actual.

`CombatPerfectBlockWindow` expresa una ventana específica de ataque mediante ticks inicial y final inclusivos. La unidad no usa reloj de pared, temporizadores ni tiempo flotante.

El orden de interpretación es:

1. Si hubo activación en este tick, el tick está dentro de la ventana perfecta y el ataque permite bloqueo perfecto, el resultado candidato es `PerfectBlock`.
2. En caso contrario, si `Block` continúa mantenido, el ataque permite bloqueo normal y el equipo satisface sus requisitos, el resultado candidato es `NormalBlock`.
3. En cualquier otro caso, el resultado es `None`.

Por ello, mantener la entrada a través de una ventana perfecta no produce un bloqueo perfecto sin un nuevo flanco de activación. Una pulsación puntual fuera de ventana no se convierte en bloqueo normal si no permanece mantenida.

## Compatibilidad de equipo

La definición de ataque conserva la autoridad de contenido sobre qué respuestas admite. Esta unidad aplica además la restricción ya aprobada de COMBAT-004: una estocada exige escudo para bloqueo normal. El bloqueo perfecto contra estocadas no exige escudo.

Barridos, agarres y ataques de área permanecen excluidos de las respuestas de bloqueo conforme a la validación existente de `CombatAttackResponseDefinition`.

## Límites deliberados

Esta unidad no:
- detecta contactos ni intersecciones físicas;
- determina si el volumen defensivo intercepta realmente el ataque;
- valida por sí sola el ciclo de vida/cancelación de la acción;
- calcula daño, Postura, resonancia ni distribución 10/90;
- inicia contraataques;
- decide animaciones;
- reemplaza a `CombatImpactResolutionCoordinator`.

El resultado es una respuesta candidata. La elegibilidad final, el contacto físico y las consecuencias continúan bajo los coordinadores autoritativos ya existentes.

## Cobertura automatizada añadida

Las pruebas verifican:
- activación dentro de ventana perfecta;
- mantenimiento sin activación nueva;
- pulsación fuera de ventana sin mantenimiento;
- pulsación fuera de ventana con mantenimiento;
- requisito de escudo para bloqueo normal contra estocada;
- ausencia de requisito de escudo para bloqueo perfecto contra estocada;
- ataque que no admite ninguna modalidad de bloqueo.

## Trabajo restante del runtime compartido

1. Integrar esta interpretación con el ciclo de vida de acciones y el scheduler de combate.
2. Conectar el resultado candidato con `CombatImpactResolutionCoordinator`, conservando sus validaciones existentes.
3. Implementar contratos neutrales para trayectorias, volúmenes y evaluación geométrica de esquiva/salto.
4. Implementar compromiso, cancelaciones y concurrencia de acciones conforme a COMBAT-003 y COMBAT-005.
5. Implementar empuje de bloqueo normal durante salto conforme a COMBAT-006.
6. Implementar oportunidades contextuales de contraataque desde pasivas desbloqueadas.
7. Añadir pruebas integrales deterministas del flujo completo a 60 Hz.

Esta primera unidad no significa que el runtime defensivo completo esté implementado.
