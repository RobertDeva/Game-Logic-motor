# Arquitectura de calculadores, coordinador, contratos y consumidores — v1

**Estado:** primera infraestructura implementada; integración progresiva en curso.  
**Alcance:** núcleo lógico de Mythical Exodus, con abstracciones preparadas para su extracción controlada a Framework-multijuegos.  
**Restricción:** esta arquitectura no autoriza cambios en fórmulas, balances ni decisiones de combate aprobadas.

## 1. Objetivo

Separar cuatro responsabilidades:

1. **Calculadores especializados:** realizan una operación matemática o una resolución de dominio acotada.
2. **Coordinador:** ejecuta los módulos en el orden requerido, recoge resultados y solicita la creación/publicación de contratos.
3. **Contratos de consumidores:** exponen resultados inmutables, tipados y versionados.
4. **Consumidores:** reciben únicamente el contrato para el que fueron registrados y ejecutan su responsabilidad.

El coordinador no contiene fórmulas de daño, resistencia, postura, movilidad ni estadísticas. Tampoco muta directamente el estado de personajes. Los calculadores ofensivo, defensivo, de resonancia, presión/recuperación de Postura, conversión Vitalidad-Postura, afinidad energética y resolución de desvío perfecto ya exponen la interfaz de módulo tipado.

## 2. Capas y dependencias

```text
Application
  CalculationCoordinator
    ├── registra relaciones productor → consumidor
    ├── ejecuta ICalculationModule<TInput, TResult>
    ├── invoca ICalculationContractFactory<TResult, TContract>
    └── publica TContract a consumidores registrados
  CombatDamageCalculationCoordinator
    ├── OffensiveDamageCalculator
    └── DefensiveDamageCalculator

Domain
  Calculators
    ├── OffensiveDamageCalculator
    ├── DefensiveDamageCalculator
    ├── ImpactResonanceCalculator
    ├── PosturePressureCalculator
    ├── VitalityPostureConversionCalculator
    ├── PostureRecoveryCalculator
    ├── EnergyAffinityResolver
    ├── PerfectDeflectResolver
    └── demás módulos especializados
  Contracts
    ├── ICalculationConsumerContract
    ├── ICalculationContractFactory<T, TContract>
    └── contratos específicos por consumidor
  Consumers
    └── ICalculationConsumer<TContract>
```

El dominio define las abstracciones y los resultados. La capa Application conoce el orden de los casos de uso y conecta módulos con consumidores. El motor anfitrión no forma parte de estas dependencias.

## 3. Contratos estructurales

- `ICalculationModule<TInput, TResult>`: punto de entrada tipado de un calculador.
- `ICalculationConsumerContract`: marca el contrato que se entrega a un consumidor y exige una versión.
- `ICalculationContractFactory<TResult, TContract>`: proyecta un resultado en un contrato de consumo.
- `ICalculationConsumer<TContract>`: consumidor tipado que solo conoce su contrato.
- `CalculationCoordinator`: registra relaciones, ejecuta módulos, crea contratos y distribuye resultados.

Las interfaces son genéricas y no requieren una jerarquía profunda de herencia. La composición y las interfaces mantienen separados los subsistemas.

## 4. Relaciones productor-consumidor

Cada consumidor se registra indicando el identificador del productor y el tipo exacto de contrato que recibe. Una misma salida puede tener varios consumidores; un consumidor no recibe contratos de otros tipos ni de productores distintos por accidente.

Las relaciones configuradas pueden consultarse mediante `GetRelationships()`. El coordinador conserva el orden de registro para que la distribución sea determinista. El registro se configura durante la composición de la aplicación; la publicación ocurre en el hilo autoritativo de simulación.

La distribución es síncrona. Las excepciones de un consumidor no se silencian: se propagan al llamador para no informar una ejecución satisfactoria cuando un consumidor ha fallado.

## 5. Ejecución y errores

`Execute` ejecuta el módulo y recibe su resultado. Una condición explícita `shouldPublish` permite evitar la creación/publicación del contrato cuando el resultado representa un fallo, por ejemplo `Result<T>.IsFailure`. El resultado original se devuelve al orquestador, que conserva el control de errores y del siguiente paso.

Un productor sin consumidores registrados puede publicar sin error y recibe un informe con cero entregas. Esto permite activar consumidores progresivamente sin acoplar los calculadores a su existencia.

## 6. Primer flujo integrado: daño de ataque

`CombatDamageCalculationCoordinator` ejecuta dos etapas:

1. `OffensiveDamageCalculator` calcula los componentes ofensivos.
2. El coordinador transforma cada potencia calculada en un `IncomingDamageComponent`, preservando su clave y tipo de daño.
3. `DefensiveDamageCalculator` calcula la mitigación por componente.
4. Se publican contratos independientes `OffensiveDamageConsumerContract` y `DefensiveDamageConsumerContract`.
5. El caso de uso devuelve ambos resultados mediante `CombatDamageCalculationResult`.

El coordinador no fusiona las fórmulas ni modifica los resultados. Los calculadores conservan sus métodos públicos anteriores para no romper consumidores existentes.

## 7. Límites deliberados de v1

Este flujo no resuelve todavía críticos, afinidades, límites de daño por clasificación de movimiento, aplicación de Vitalidad/Postura, bloqueo perfecto, estados alterados ni detección física. Esas responsabilidades requieren sus propios módulos, contratos y relaciones según las decisiones de combate vigentes.

La implementación defensiva actual conserva su fórmula y sus entradas actuales. El contrato `DefenseStatisticsContract` ya existente no se considera automáticamente integrado en esa fórmula. La política objetivo de defensa/absorción descrita en la documentación de estadísticas derivadas se mantiene separada hasta una migración específica y pruebas que acrediten la equivalencia aprobada.

La implementación tampoco convierte las reglas particulares de Mythical Exodus en políticas universales del framework.

## 8. Criterios para extraer al framework

La extracción a Framework-multijuegos se hará cuando las abstracciones hayan demostrado su estabilidad en al menos un flujo real. Se trasladarán únicamente las interfaces y mecanismos genéricos; los contratos de daño, las fórmulas, los identificadores de productores y las reglas de combate permanecerán en Mythical Exodus.

No se introducirán un service locator global, un contrato universal con todos los datos, una jerarquía obligatoria de clases base ni dependencias directas entre calculadores especializados.
