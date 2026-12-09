# Integración de recursos de combate del jugador — v1.0

**Estado:** Implementación inicial integrada en `main`; PR #3 fusionada y CI de PR y post-merge superadas.  
**Alcance:** Vitalidad máxima, Postura máxima y tasa base de recuperación de Postura.

## Autoridad de los valores

La fuente de los máximos del jugador es el snapshot producido por `DerivedStatisticsCalculator`:

- `MaximumVitality`: máximo de Vitalidad del jugador (500–5.000 PV según el perfil).
- `MaximumPosture`: máximo de Postura (100–275 puntos).
- `PostureRecoveryRate`: tasa base expresada en **porcentaje por segundo**, con rango 5–8.

No se duplican fórmulas de atributos en los recursos ni en el sistema temporal de recuperación.

## Inicialización

`PlayerCombatResourceFactory` construye el estado inicial del jugador usando los valores del snapshot:

- Una barra inicial de Vitalidad, llena hasta su máximo derivado.
- Una reserva independiente de Postura, llena hasta su máximo derivado.
- Identificadores de recurso proporcionados por la capa que crea la entidad.

La fábrica es específica del jugador. Los perfiles de enemigos, enemigos resistentes y jefes conservan sus propias barras y máximos definidos por arquetipo/fase; no se les aplica el límite de Vitalidad del jugador.

## Recuperación

`DerivedPostureRecoveryCalculator` conecta la estadística derivada con `PostureRecoveryCalculator`:

1. Lee `PostureRecoveryRate` y valida que la unidad sea `PercentPerSecond`.
2. Convierte el valor 5–8 a la fracción 0,05–0,08 que consume la regla temporal.
3. Calcula la Vitalidad actual y máxima sumando todas las barras del combatiente.
4. Utiliza el máximo de Postura del estado dinámico.
5. Delega el cálculo temporal existente, que conserva COMBAT-001: recuperación normal del 5–8 %/s, el 10 % de la tasa normal bajo presión y la penalización compuesta por Vitalidad inferior al 80 %.

La integración no introduce regeneración pasiva de Vitalidad ni de energías. Solo calcula la recuperación de Postura ya aprobada.

## Separación de responsabilidades

- `DerivedStatisticsCalculator`: determina máximos y tasa base desde atributos.
- `PlayerCombatResourceFactory`: inicializa el estado de recursos del jugador.
- `CombatantResourceState` / `VitalityTrack` / `ResourcePool`: conservan el estado actual e inmutable de los recursos.
- `DerivedPostureRecoveryCalculator`: adapta las unidades derivadas y delega la regla temporal.
- `PostureRecoveryCalculator` y `PostureRecoveryApplier`: conservan cálculo y aplicación de recuperación.

## Validación

La PR #3 fue fusionada en `main`. Los workflows de CI de la PR y post-merge finalizaron correctamente con Restore, Build y Test satisfactorios. Las pruebas cubren inicialización desde snapshot, perfiles extremos, validación/conversión de unidad, recuperación máxima, penalización compuesta por Vitalidad y recuperación bajo presión.

## Fuera de alcance

Esta integración no migra todavía defensa, absorción, resonancia, movilidad, carga ni el ciclo completo de impacto. Tampoco cambia la política de Vitalidad de enemigos ni la estructura de barras múltiples de jefes.
