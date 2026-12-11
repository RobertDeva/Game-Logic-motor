# Implementación del calculador central de estadísticas derivadas v1.0

**Estado:** calculador puro, caché selectiva, actualización revisionada y composición de modificadores independientes integrados. Los modificadores se aplican después del snapshot base y antes de proyectar contratos de combate; no mutan atributos permanentes. La CI de PR #17 completó Restore, Build y Tests correctamente (356/356 pruebas, 0 warnings y 0 errors).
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
8. Cálculo selectivo individual de las 54 estadísticas, incluyendo prerrequisitos de energías fusionadas y altura de salto.
9. Caché por entidad: invalidación directa/transitiva, preservación de resultados no afectados, revisiones y ausencia de recálculo cuando los atributos no cambian.

Validación vigente del conjunto completo mediante GitHub Actions (.NET 8): Restore, Build y Test completados correctamente; 347 pruebas aprobadas, 0 fallidas, 0 warnings y 0 errors. Ejecución: [GitHub Actions](https://github.com/RobertDeva/Game-Logic-motor/actions/runs/48699945336).

## 7. Estado de integración de consumidores

| Área | Estado comprobado |
|---|---|
| Vitalidad máxima, Postura máxima y recuperación | Consumidas por los contratos/fábricas de recursos y el sistema temporal de combate |
| Defensa plana y absorción | Consumidas por `DefensiveDamageCalculator`, con límite ordinario conjunto del 60 % |
| Estabilidad, potencia y resistencia a ruptura | Integradas en el pipeline de Resonancia conforme a sus contratos específicos |
| Ofensiva | El daño permanece bajo `OffensiveDamageCalculator`; no se duplica el bono universal de Voluntad en la estadística de Artes |
| Energías básicas/superiores | Máximos derivados disponibles; reservas runtime todavía pendientes |
| Movilidad, esquiva y salto | Contratos disponibles; integración con acciones y geometría pendiente |
| Capacidad de carga/equipamiento | Contratos disponibles; integración con equipamiento pendiente |
| Artes, efectos y exploración | Contratos disponibles; integración de sus consumidores pendiente |

Siguientes tareas:
1. Conectar la actualización de atributos de un personaje ya adjunto con la caché y definir el cambio de máximos/valores actuales de recursos.
2. Integrar reservas runtime de Aura, Maná, Prana y energías superiores sin regeneración pasiva.
3. Conectar movilidad, carga, Artes, estados alterados y exploración a sus consumidores autorizados.
4. Añadir pruebas de integración ampliadas para jugador, enemigos, élites y jefes con perfiles independientes.
5. Mantener la separación entre fórmulas del jugador y perfiles de balance de enemigos.

**Criterio de cierre global:** todos los consumidores previstos deben estar integrados y probados; la aceptación del calculador puro no equivale al cierre de esta auditoría.
