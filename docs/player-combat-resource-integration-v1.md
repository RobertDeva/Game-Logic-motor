# Integración de recursos de combate del jugador — v1.0

**Estado:** implementación inicial integrada en `main`; contrato de entrada migrado a `DerivedStatisticsConsumerContracts.V1`.  
**Alcance:** Vitalidad máxima, Postura máxima y tasa base de recuperación de Postura.

## Autoridad de los valores

La fuente de los máximos y de la tasa base es `DerivedStatisticsCalculator`, proyectada por `DerivedStatisticsContractFactory` en `ResourceStatisticsContract`.

- `MaximumVitality`: máximo de Vitalidad del jugador.
- `MaximumPosture`: máximo de Postura.
- `PostureRecoveryRate`: tasa base en porcentaje por segundo.
- Aura, Maná, Prana y energías superiores ya forman parte del mismo contrato, pero todavía no tienen reservas runtime integradas.

Los consumidores no reciben atributos primarios ni vuelven a calcular las estadísticas derivadas.

## Inicialización

`PlayerCombatResourceFactory` consume exclusivamente `ResourceStatisticsContract` y construye:

- Una barra inicial de Vitalidad, llena hasta su máximo derivado.
- Una reserva independiente de Postura, llena hasta su máximo derivado.
- Identificadores de recurso proporcionados por la capa que crea la entidad.

La fábrica es específica del jugador. Los perfiles de enemigos, enemigos resistentes y jefes conservan sus propias barras y máximos definidos por arquetipo/fase; no se les aplica el límite de Vitalidad del jugador.

## Recuperación

`DerivedPostureRecoveryCalculator` consume `ResourceStatisticsContract` y conecta la tasa derivada con `PostureRecoveryCalculator`:

1. Lee `PostureRecoveryRate`, cuyo tipo genérico ya expresa la unidad `PercentPerSecondUnit`.
2. Convierte explícitamente el porcentaje 5–8 a la fracción 0,05–0,08 requerida por la regla temporal.
3. Calcula la Vitalidad actual y máxima sumando todas las barras del combatiente.
4. Utiliza el máximo de Postura del estado dinámico.
5. Delega el cálculo temporal de COMBAT-001: recuperación normal derivada del 5–8 %/s o tasa fija de 0,5 %/s bajo presión, aplicando a ambas la penalización compuesta por Vitalidad inferior al 80 %.

La integración no introduce regeneración pasiva de Vitalidad ni de energías. Solo calcula la recuperación de Postura ya aprobada.

## Separación de responsabilidades

- `DerivedStatisticsCalculator`: determina máximos y tasa base desde atributos.
- `DerivedStatisticsContractFactory`: valida IDs/unidades y crea las vistas contractuales por subsistema.
- `ResourceStatisticsContract`: expone únicamente los valores que necesita el subsistema de recursos.
- `PlayerCombatResourceFactory`: inicializa el estado de recursos del jugador.
- `DerivedPostureRecoveryCalculator`: adapta la tasa contractual y delega la regla temporal.
- `PostureRecoveryCalculator` y `PostureRecoveryApplier`: conservan cálculo y aplicación de recuperación.

## Validación

La integración inicial fue fusionada en la PR #3. Esta PR migra sus dos consumidores al contrato tipado y añade pruebas que verifican la proyección completa de las 54 estadísticas, la validación de unidades y la continuidad del comportamiento de recursos.

## Fuera de alcance

Esta integración no migra todavía defensa, absorción, resonancia, movilidad, carga ni el ciclo completo de impacto. Tampoco cambia la política de Vitalidad de enemigos ni la estructura de barras múltiples de jefes.
