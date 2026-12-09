# Arquitectura de calculadores, coordinadores, contratos y consumidores — v1

**Estado:** infraestructura genérica y primer flujo integral de impactos implementados; validación automatizada aprobada.  
**Alcance:** núcleo lógico de Mythical Exodus.  
**Extracción:** las abstracciones genéricas se extraerán a `Framework-multijuegos` mediante el proceso autónomo asignado; esta rama no modifica ese repositorio.  
**Restricción:** esta arquitectura no autoriza cambios en fórmulas, balances ni decisiones de combate aprobadas.

## 1. Responsabilidades

La arquitectura separa cuatro responsabilidades:

1. **Calculadores especializados:** ejecutan una fórmula o cálculo de dominio acotado. No conocen consumidores ni coordinadores.
2. **Coordinadores de caso de uso:** solicitan cálculos, determinan su orden, transforman salidas en entradas de la siguiente etapa y ensamblan el resultado completo. No duplican fórmulas.
3. **Contratos de consumidores:** exponen resultados inmutables, tipados y versionados.
4. **Consumidores:** reciben el contrato de su ruta y ejecutan una responsabilidad concreta, como actualizar el estado autoritativo, publicar un evento o actualizar la elegibilidad de una acción.

Hay dos piezas de coordinación distintas, con responsabilidades complementarias:

- `CombatImpactResolutionCoordinator` es el coordinador central del flujo lógico de un impacto de combate.
- `CalculationCoordinator` es el distribuidor genérico de contratos: registra relaciones productor-consumidor y entrega los contratos a los consumidores registrados.

El distribuidor genérico no conoce reglas de Mythical Exodus. El coordinador de impacto no contiene fórmulas de daño ni mantiene el estado persistente de los combatientes.

## 2. Capas y dependencias

```text
Application
  CombatImpactResolutionCoordinator
    ├── OffensiveDamageCalculator
    ├── EnergyAffinityResolver
    ├── DefensiveDamageCalculator
    ├── ImpactResonanceCalculator
    ├── CombatPosturePressureComposer
    │     └── VitalityPostureConversionCalculator
    └── CombatResourceImpactApplier
          |
          v
  CalculationCoordinator
    ├── registra productor + tipo de contrato → consumidor
    ├── crea/publica contratos tipados
    └── expone el grafo de relaciones

  Consumers
    ├── CombatantCombatStateConsumer
    ├── MuertebenditaEligibilityConsumer
    └── CombatImpactEventConsumer

Domain
  ICalculationModule<TInput, TResult>
  ICalculationConsumerContract
  ICalculationContractFactory<TResult, TContract>
  ICalculationConsumer<TContract>
  calculadores y resultados específicos de Mythical Exodus
```

El dominio define contratos, datos y resultados. Application conoce el orden de los casos de uso y conecta módulos con consumidores. El motor anfitrión no forma parte de estas dependencias.

## 3. Contratos estructurales

- `ICalculationModule<TInput, TResult>`: punto de entrada tipado de un calculador.
- `ICalculationConsumerContract`: marca el contrato entregado a consumidores y exige una versión.
- `ICalculationContractFactory<TResult, TContract>`: proyecta un resultado en un contrato de consumo.
- `ICalculationConsumer<TContract>`: consumidor tipado que solo conoce su contrato.
- `CalculationCoordinator`: registra relaciones, publica contratos y expone el grafo productor-consumidor.

Las interfaces son genéricas y no requieren una jerarquía profunda de herencia. Se priorizan composición, tipos explícitos y dependencias inyectadas.

## 4. Relaciones productor-consumidor

Cada consumidor se registra con un identificador de productor y el tipo exacto de contrato que recibe. Una misma salida puede tener varios consumidores. El mismo consumidor no puede registrarse dos veces para la misma ruta.

Las relaciones configuradas pueden consultarse mediante `GetRelationships()`. El coordinador conserva el orden de registro para que la distribución sea determinista. El registro se configura durante la composición de la aplicación; la publicación ocurre en el hilo autoritativo de simulación.

La distribución es síncrona. Las excepciones de un consumidor no se silencian: se propagan al llamador. Los sinks del runtime deben aplicar las actualizaciones de forma idempotente y coherente con su propietario de estado. La distribución entre consumidores y las publicaciones sucesivas no constituyen una transacción: si un consumidor falla, los consumidores anteriores pueden haber completado ya su trabajo. El propietario del estado debe garantizar atomicidad para las actualizaciones relacionadas (por ejemplo, ambos combatientes de un mismo impacto) y los eventos externos deben usar entrega idempotente/outbox o un mecanismo equivalente. El coordinador no ofrece rollback de efectos externos.

## 5. Ejecución y errores

`CalculationCoordinator.Execute` exige una condición explícita para ejecutar un módulo, crear su contrato y decidir si se publica. El predicado es obligatorio; no existe publicación implícita por omitirlo. Esto evita que un resultado fallido de tipos como `Result<T>` se entregue accidentalmente a consumidores.

El coordinador de caso de uso también puede ejecutar módulos directamente cuando necesita componer varias salidas antes de publicar cualquier contrato. En el flujo de impacto, los contratos se publican después de que todas las etapas de cálculo y aplicación inmutable hayan terminado correctamente.

Un productor sin consumidores registrados puede publicar sin error y recibe un informe con cero entregas. Los calculadores no se acoplan a la existencia de consumidores.

## 6. Flujo canónico de impacto de combate

`CombatImpactResolutionCoordinator` es el punto único de coordinación de un impacto. El flujo está documentado en `combat-impact-resolution-v1.md`.

1. Valida la respuesta defensiva contra la definición del ataque y el resultado temporal suministrado por el sistema de acciones.
2. Calcula los componentes ofensivos.
3. Separa componentes físicos bloqueados de componentes que alcanzan defensa.
4. Aplica afinidad energética cuando el componente declara las dos energías implicadas.
5. Aplica modificadores críticos o de contraataque solo cuando el sistema upstream suministra una confirmación explícita.
6. Calcula defensa plana, resistencia, absorción, vulnerabilidad e inmunidad por componente.
7. Aplica el límite postmitigación de 2.500 únicamente a golpes normales del jugador.
8. Aplica daño a Vitalidad y deriva presión de Postura usando el daño realmente aplicado.
9. Calcula resonancia de los componentes físicos bloqueados, distribuye la presión y aplica la resistencia postural derivada.
10. Aplica presión y actualiza Deuda de Impacto en los estados inmutables.
11. Publica los contratos finales a los consumidores.

Los componentes físicos bloqueados no producen daño directo a Vitalidad; los componentes elementales/no físicos atraviesan el bloqueo. El bloqueo perfecto usa una única resolución de resonancia y distribución 10/90. El antiguo `PerfectDeflectResolver` se retiró porque mantenía un flujo paralelo incompatible con COMBAT-002.

La defensa consume `DefenseStatisticsContract`: defensa plana derivada y absorción se componen con los perfiles de contenido. Cuando se proporciona el contrato derivado, la suma de resistencia y absorción ordinaria no supera el 60 %.

## 7. Consumidores reales

`CombatImpactConsumerRegistration.Register` registra explícitamente:

- `CombatantCombatStateConsumer`: entrega el estado nuevo de Vitalidad/Postura y la Deuda de Impacto al propietario autoritativo del combatiente mediante `ICombatantCombatStateSink`.
- `MuertebenditaEligibilityConsumer`: informa si la Postura quedó rota o la Vitalidad se agotó mediante `IMuertebenditaEligibilitySink`. No ejecuta Muertebendita automáticamente.
- `CombatImpactEventConsumer`: entrega el resultado completo al sistema de eventos mediante `ICombatImpactEventSink`.

Los sinks concretos pertenecen al runtime que posee el estado del mundo. No se introduce un service locator ni se acopla el dominio a Unity, Unreal u otro motor.

Los resultados especializados de ofensiva, afinidad, defensa, resonancia y conversión directa también tienen contratos y rutas tipadas para consumidores adicionales.

## 8. Límites deliberados

La integración actual no inventa ni sustituye decisiones pendientes:

- La probabilidad crítica no se calcula porque la curva de probabilidad aún no está aprobada. El pipeline puede aplicar el multiplicador derivado cuando recibe un crítico ya confirmado.
- La ventana temporal de bloqueo perfecto y la elegibilidad contextual del contraataque se suministran desde el sistema de acciones; no se fijan tiempos nuevos.
- La detección de hitboxes, colisiones continuas, trayectorias y evasión espacial pertenece a la integración física y sus adaptadores.
- Daño periódico, peligros ambientales y caídas de COMBAT-008 requieren sus propios tipos de interacción y flujos.
- La descarga temporal de Deuda de Impacto debe conectarse al tick de simulación; la fórmula pura de decaimiento ya existe.
- Muertebendita continúa siendo una acción solicitada y validada, no una ejecución automática por el consumidor de elegibilidad.

## 9. Criterios de extracción al framework

La extracción a `Framework-multijuegos` se realizará de forma autónoma y controlada. Los candidatos genéricos son las interfaces de módulos, contratos, fábricas, consumidores, el distribuidor y el mecanismo de registro de relaciones.

Permanecen en Mythical Exodus:

- fórmulas de daño, defensa, afinidad y resonancia;
- contratos con estadísticas específicas del juego;
- límites de daño, distribución 10/90 y reglas de bloqueo;
- conversión Vitalidad→Postura, Muertebendita y reglas de recursos;
- identificadores de productores y perfiles de contenido específicos.

La extracción se hará después de validar las abstracciones en este flujo real, sin introducir reglas de Mythical Exodus en políticas universales del framework.
