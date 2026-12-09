# Cálculo defensivo — Mythical Exodus

**Estado:** el cálculo defensivo consume ahora `DefenseStatisticsContract` cuando se invoca desde el flujo integral de impactos; la fórmula y la política se mantienen alineadas con [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md).  
**Fuente matemática:** docs/combat-mathematical-model.md, secciones 6 y 22.

## Fórmula aplicada por componente

Para cada componente entrante y su perfil de defensa por tipo de daño:

- Defensa plana: potencia posterior = max(0, potencia ofensiva − defensa plana).
- Resistencia estadística: contribución = límite configurado por tipo × curva v1.0 de Resistencia (atributo Endurance en el código).
- Resistencia total: clamp(contribución estadística + resistencia de equipo + resistencia de estado, mínimo configurado, máximo configurado).
- Daño final: potencia posterior × (1 − resistencia total) × multiplicador de vulnerabilidad.
- Inmunidad explícita: bloquea el componente y produce cero daño, independientemente de los demás parámetros.

El límite de contribución de Resistencia estadística no puede superar 0,20 (20 %) por tipo, como establece el modelo v1.0. Los límites mínimo y máximo de resistencia total se suministran por contenido; el máximo global definitivo no se inventa aquí. Las resistencias de equipo y estado pueden ser negativas para representar reducciones, pero el resultado queda dentro de los límites configurados. Vulnerabilidad es un multiplicador separado.

## Contratos

- DamageTypeId: identificador estable del tipo de daño.
- IncomingDamageComponent: clave del componente, tipo y potencia ofensiva ya calculada.
- DamageResistanceProfile: defensa plana, contribución máxima de Resistencia, resistencias de equipo/estado, límites totales, vulnerabilidad e inmunidad.
- DefensiveDamageCalculator: calcula cada componente independientemente y suma el daño final previo a la aplicación a Vitalidad.
- DefensiveDamageCalculationResult: detalle auditable por componente y total. Cuando se usa el contrato derivado, el resultado expone por separado defensa plana derivada, absorción derivada, resistencia estadística, resistencia de equipo y resistencia de estado.

## Límites

Este bloque no modifica la potencia ofensiva de origen, no calcula afinidades energéticas ni críticos, no aplica redondeo y no cambia recursos. El resultado todavía debe pasar por CombatResourceImpactApplier para aplicarse a Vitalidad. Los perfiles por armadura, enemigo y tipo de daño son datos de contenido y no se inventan como presets de balance.


## Política objetivo de estadísticas derivadas v1.0

La implementación actual descrita arriba todavía no consume la matriz completa de atributos ni la absorción derivada. La política objetivo queda fijada en `derived-statistics-balance-v1.md`:

- Defensa plana física derivada: `100 F(Vitalidad) + 25 F(Fuerza) + 25 F(Resistencia)`, máximo 150.
- Defensa plana elemental por tipo: `20 F(Vitalidad) + 20 F(Resistencia) + 20 F(Armonía)`, máximo 60.
- Absorción física derivada: `15 % F(Vitalidad) + 15 % F(Resistencia)`, máximo 30 %.
- Absorción elemental derivada: `12,5 % F(Resistencia) + 12,5 % F(Armonía) + 5 % F(Vitalidad)`, máximo 30 %.
- Resistencia porcentual y absorción son salidas separadas. Su suma ordinaria por tipo se limita a 60 % antes de aplicar vulnerabilidad.
- Inmunidad explícita sigue siendo una regla independiente.

La fórmula objetivo de daño por componente es:

`D = max(0, P - DEF) × (1 - min(0,60, max(0, R_total + A_total))) × M_vulnerabilidad`.

**Estado de integración:** defensa plana derivada y absorción derivada se consumen mediante `DefenseStatisticsContract`. La suma de resistencia y absorción ordinaria queda limitada al 60 % cuando ese contrato está presente. Los tipos sin una estadística derivada definida siguen utilizando exclusivamente su perfil de contenido. Las pruebas de integración están en `CombatImpactResolutionCoordinatorTests`.
