# Cálculo ofensivo — Mythical Exodus

**Estado:** primera implementación del cálculo ofensivo de dominio.  
**Fuente matemática:** docs/combat-mathematical-model.md, secciones 5 y 22 (escalado v1.0).

## Alcance implementado

Para cada componente ofensivo se calcula:

1. Curva normalizada de cada atributo declarado, según el perfil versionado v1.0.
2. Factor de escalado: 1 + suma de (coeficiente × curva del atributo).
3. Attack Rating: potencia base × factor de escalado.
4. Multiplicadores configurados de movimiento, Arte/habilidad y condición del equipo.
5. Multiplicador universal de Voluntad: 1 + 0.15 × curva de Voluntad.
6. Potencia final del componente y suma de los componentes.

La suma de coeficientes de escalado por componente está limitada a 0.75, como establece la sección 22.3 del modelo. Cada componente declara explícitamente qué atributos participan. En el perfil v1.0 solo Fuerza, Destreza y Armonía pueden ser coeficientes de escalado directo de daño. Voluntad se aplica exclusivamente como multiplicador universal separado. Vitalidad, Agilidad, Resistencia y Ruptura no se admiten como coeficientes directos de daño en este modelo.

## Curvas v1.0

AttributeScalingCurveSet.Version1 contiene los pesos documentados para las ocho estadísticas. Cada curva usa los tramos 1–25, 26–50, 51–75 y 76–99, normalizados para que el valor 1 produzca 0 y el 99 produzca 1. Los pesos y la fórmula se centralizan en el dominio y no se dispersan como constantes por cada arma.

## Contratos

- AttributeScalingCoefficient: estadística y coeficiente explícito no negativo.
- OffensiveDamageComponentDefinition: clave única, potencia base, coeficientes y multiplicadores de movimiento, habilidad y condición.
- OffensiveDamageCalculator: función pura sobre atributos y definiciones de componentes.
- OffensiveDamageCalculationResult: salida por componente y potencia total, antes de defensa.

## Límites deliberados

Este bloque no calcula defensa plana, resistencias, vulnerabilidades, inmunidades, afinidades, críticos ni daño final aplicado. Tampoco aplica presión de Postura ni redondea valores intermedios. Voluntad se aplica una sola vez al daño de Vitalidad y no aumenta Postura. Los coeficientes y multiplicadores concretos pertenecen a los datos de armas, movimientos y Artes; no se inventan perfiles de contenido en esta implementación.


## Restricciones de arma y límite de impacto: responsabilidad pendiente

Este cálculo trabaja con componentes ofensivos y no representa por sí mismo una definición completa de arma. La validación del contenido del arma debe garantizar:
- máximo de 400 puntos físicos a +10 antes del escalado;
- suma de todos los componentes secundarios de daño no superior a 300 a +10;
- suma de coeficientes directos no superior a 0,75 por componente.

Este servicio tampoco aplica el límite de 2.500 por golpe normal: entrega potencia ofensiva previa a defensa. El límite debe aplicarse en el resolvedor final del impacto, después de sumar los componentes postmitigación y antes de construir el impacto que se aplicará a Vitalidad. No debe introducirse aquí, porque todavía no se conocen la defensa del objetivo ni la clasificación del movimiento como golpe normal, Arte o estado.
