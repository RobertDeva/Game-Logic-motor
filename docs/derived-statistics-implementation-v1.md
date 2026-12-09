# Implementación del calculador central de estadísticas derivadas v1.0

**Estado:** calculador puro implementado; compilación y pruebas automatizadas superadas en GitHub Actions (.NET 8, 270/270 pruebas en el conjunto completo del repositorio). La integración de consumidores sigue pendiente. Los consumidores de combate todavía no se han migrado.
**Baseline de diseño:** [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md).
**Matriz funcional:** [derived-statistics-authoritative-matrix.md](derived-statistics-authoritative-matrix.md).

## 1. Ubicación

- Implementación: `src/MythicalExodus.Domain/Statistics/DerivedStatisticsCalculator.cs`.
- Pruebas: `tests/MythicalExodus.Domain.Tests/Statistics/DerivedStatisticsCalculatorTests.cs`.

El calculador vive en Domain: no depende de Application, Infrastructure, reloj, aleatoriedad, persistencia, motor gráfico ni estado mutable.

## 2. Contrato

Entrada:
- `CharacterAttributes`, inmutable, ocho atributos entre 1 y 99.

Salida:
- `DerivedStatisticsSnapshot`, inmutable y completo.
- 54 identificadores tipados `DerivedStatisticId`.
- Cada salida conserva su unidad mediante `DerivedStatisticUnit`.
- Cada contribución conserva atributo, categoría Principal/Secundaria, presupuesto máximo, valor normalizado y contribución aplicada.
- El snapshot rechaza conjuntos incompletos y no expone un diccionario mutable.

La traza de contribuciones permite auditar por qué un valor final tiene ese resultado, sin volver a inferir la matriz desde código de consumo.

## 3. Curva aislada y versionada

La implementación usa `DerivedAttributeScalingCurveSet.Version1` (`DerivedStatsCurve.V1`) con dominio matemático 0–99 y cinco tramos:

| Intervalo | Peso marginal |
|---|---:|
| 0–10 | 1,00 |
| 10–30 | 0,75 |
| 30–60 | 0,45 |
| 60–80 | 0,25 |
| 80–99 | 0,10 |

La curva se normaliza por 45,4. Es continua, estrictamente creciente y llega exactamente a 1 en 99.

**No sustituye** `AttributeScalingCurveSet.Version1` (cuatro tramos específicos por atributo), que permanece intacta y sigue siendo la curva del cálculo ofensivo actual. Así se evita alterar el balance de daño ya implementado.

## 4. Salidas implementadas

Las 54 salidas cubren:
- Vitalidad máxima, Aura, Maná, Prana y las tres energías superiores.
- Defensa plana física y cinco defensas elementales.
- Absorción física y cinco absorciones elementales.
- Postura máxima, recuperación, estabilidad, resistencia a ruptura y rating de potencia de ruptura.
- Resistencia y acumulación de veneno, sangrado y congelamiento.
- Movimiento, carrera, velocidad/distancia de esquiva, velocidad/altura de salto.
- Velocidad de ataque, lanzamiento de Artes y recuperación de acciones.
- Multiplicadores de crítico, contraataque y precisión.
- Capacidad total, de armas, armaduras y accesorios.
- Potencia y coste energético de Artes; potencia y duración de efectos; resistencia temporal a estados negativos.
- Descubrimiento, probabilidad relativa de materiales y eficacia de recolección.

El poder de ataque físico/elemental no se vuelve a calcular aquí: el daño sigue bajo `OffensiveDamageCalculator`, con escalado declarado por componente y el bono universal de Voluntad aplicado una sola vez. El multiplicador de potencia de Artes de este snapshot excluye expresamente el bono universal de Voluntad para impedir doble contabilización.

## 5. Reglas de aislamiento

- No cambia `CharacterAttributes` ni sus límites 1–99.
- No modifica `AttributeScalingCurveSet.Version1`.
- No modifica los calculadores ofensivo, defensivo, Resonancia, recuperación o conversión Vitalidad→Postura.
- No aplica modificadores de equipo, efectos temporales, carga equipada ni escalado de enemigos.
- No regenera Vitalidad ni energías.
- No calcula daño final ni altera los topes de daño.
- No cambia las relaciones de la matriz.

Las estadísticas derivadas son una instantánea de atributos y política de balance. Una fase posterior deberá componer equipo/modificadores mediante contratos explícitos y conectar cada salida a su consumidor autorizado.

## 6. Pruebas automatizadas añadidas

La suite cubre:
1. Normalización, continuidad en límites de tramo y monotonía de la curva.
2. Máximos de todas las familias de estadísticas.
3. Completitud del snapshot y unidades.
4. Conservación de Vitalidad como influencia Principal y de los otros siete atributos como Secundarias.
5. Cambio de una sola estadística primaria: solo cambian salidas que declaran esa influencia.
6. Distribuciones iniciales de las tres clases.
7. Barrido determinista de 2.000 combinaciones para rangos, valores finitos y límites.

Validación ejecutada mediante el pipeline .NET 8 del repositorio: Restore, Build y Test completados correctamente; 270 pruebas aprobadas, 0 fallidas. Ejecución: [GitHub Actions](https://github.com/RobertDeva/Game-Logic-motor/actions/runs/48279368130).

## 7. Integración pendiente

Tras validar esta pieza:
1. Adaptar `DefensiveDamageCalculator` para consumir defensa plana y absorción derivadas, conservando el límite común de mitigación ordinaria del 60 %.
2. Suministrar `MaximumVitality`, `MaximumPosture` y `PostureRecoveryRate` a los contratos de recursos y recuperación sin duplicar cálculos.
3. Suministrar `PostureStability` y `PostureBreakPowerRating` a Resonancia; definir una única etapa para `PostureBreakResistance`.
4. Conectar movilidad, carga, Artes, estados alterados y exploración en sus subsistemas respectivos.
5. Añadir pruebas de integración de jugador, enemigo normal, élite y jefe. Los enemigos seguirán utilizando perfiles propios y no el límite de 5.000 PV del jugador.

**Criterio de cierre de esta fase:** compilación y pruebas automatizadas correctas para el calculador puro. La auditoría integral de estadísticas derivadas seguirá abierta hasta completar la integración de consumidores y sus pruebas.
