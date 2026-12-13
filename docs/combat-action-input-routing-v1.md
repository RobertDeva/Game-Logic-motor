# Enrutamiento de comandos de combate — v1

**Estado:** integrado en la rama de trabajo de la Fase 1; pendiente de CI y revisión antes de fusionar.
**Responsabilidad:** traducir comandos normalizados del cliente a solicitudes de acción del scheduler compartido.
**Autoridad temporal:** reloj lógico del encuentro, en ticks enteros.

## Diseño

`CombatActionInputRouter` es el límite entre el adaptador de entrada y `CombatEncounterActionScheduler`. No lee teclado, mando, pantalla táctil ni dispositivos. El adaptador externo convierte esos eventos en comandos lógicos y fotogramas normalizados.

Para comandos discretos, `Submit` recibe:
- `CombatActionRequest`: identificador de acción y combatiente solicitante;
- `CombatScheduledActionKind`: categoría funcional del comando;
- `CombatActionTimelineDefinition`: línea temporal autorizada;
- `CombatActionConcurrencyProfile`: compatibilidades declaradas por el contenido.

El router exige que el identificador del comando coincida con el de su línea temporal y entrega la solicitud al scheduler. La evaluación de precondiciones mediante `CombatActionValidator` debe realizarse antes de llamar al router; el router no sustituye la validación de dominio ni aplica costes o efectos.

La misma ruta permite conectar ataques, esquiva, salto, habilidades, artes, consumibles y carrera. El contenido aporta la línea temporal y las compatibilidades; el router no inventa duraciones ni ventanas de cancelación.

## Entrada Block

`SubmitBlockInput` usa `CombatBlockInputInterpreter` en el tick actual del scheduler:
- devuelve un intent por fotograma para la resolución defensiva de ese tick;
- conserva el flanco de pulsación y el estado mantenido como datos distintos;
- solicita una acción Block cuando corresponde;
- evita crear solicitudes duplicadas mientras ya existe una acción Block activa o pendiente;
- conserva el intent incluso cuando no necesita crear otra instancia, de modo que una nueva pulsación dentro de la ventana perfecta no se pierde.

El intent debe asociarse al impacto del mismo tick. No debe guardarse como estado global permanente ni reutilizarse para impactos posteriores.

La liberación no cancela ni elimina retroactivamente la instancia programada: el intent de ese fotograma indica `IsHeld=false`, por lo que el bloqueo normal no será efectivo. La acción existente conserva su propia línea temporal. No se ha añadido una regla de cancelación de Block al soltar el botón.

## Compatibilidad concurrente simétrica

La compatibilidad de Dodge, Jump y Run se evalúa sin depender del orden de llegada de los comandos. La acción concurrente declara la compatibilidad:
- ofensiva con Dodge: `IsDodgeCompatible`;
- ofensiva/Block/habilidad/arte durante Jump: `IsAirCompatible`;
- ofensiva/habilidad/arte/consumible durante Run: `IsRunCompatible`.

Por ejemplo, iniciar primero una acción ofensiva compatible y solicitar Dodge después produce el mismo resultado que iniciar Dodge primero y solicitar el ataque después. Las restricciones explícitas y las ventanas de cancelación siguen teniendo prioridad.

## Límites

Esta integración no:
- lee dispositivos ni define asignaciones de botones;
- crea automáticamente definiciones de acción, duraciones o ventanas;
- ejecuta `CombatActionValidator` por sí sola;
- conecta todavía el intent Block con `CombatDefenseResponseResolver` y `CombatImpactResolutionCoordinator`;
- detecta contacto geométrico ni produce movimiento;
- implementa contraataques contextuales.

La siguiente integración es transportar el intent Block y la fase real de su instancia al resolver del impacto, y validar que el resultado defensivo llegue una sola vez al coordinador central sin alterar COMBAT-002.
