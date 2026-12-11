# Política de coste de progresión — v1.0

**Estado:** implementada en Domain y conectada a la compra transaccional de puntos de atributo.

## 1. Regla activa

El coste depende únicamente del nivel general objetivo. Es igual para todas las clases y para cualquier atributo comprado a ese nivel.

Para un nivel objetivo x:

C_activo(x) = round(C_original(x) × 0.90)

La reducción uniforme del 10 % se aplica a cada nivel individualmente; no se calcula como un descuento sobre el coste acumulado. El resultado se redondea al entero más cercano usando MidpointRounding.AwayFromZero.

## 2. Curva original conservada

Para x entre 2 y 12 se usa la tabla de referencia:

| Nivel objetivo | Coste original |
|---:|---:|
| 2 | 673 |
| 3 | 689 |
| 4 | 706 |
| 5 | 723 |
| 6 | 740 |
| 7 | 757 |
| 8 | 775 |
| 9 | 793 |
| 10 | 811 |
| 11 | 829 |
| 12 | 847 |

Para x desde 13:

C_original(x) = round(0.02x³ + 3.06x² + 105.6x − 895)

La curva original también redondea al entero más cercano antes de aplicar el multiplicador 0.90. Ambas etapas usan MidpointRounding.AwayFromZero. El resultado activo mínimo es 1.

## 3. Implementación

ProgressionCostCalculator ofrece:
- GetOriginalCostForTargetLevel(x): coste original para trazabilidad;
- GetCostForTargetLevel(x): coste activo aprobado;
- GetCumulativeCostThroughLevel(x): suma de los costes activos desde el objetivo 2 hasta x.

El rango global de niveles objetivo admitido por el calculador es 2–753. El límite efectivo de cada personaje sigue derivándose de sus ocho atributos iniciales y del máximo 99 por atributo.

PurchaseAttributePoint obtiene automáticamente el coste para el nivel actualizado del personaje, debita una wallet inmutable y confirma en una sola transacción el atributo, el saldo y el estado de combate. El llamador no puede suministrar un coste arbitrario.

## 4. Valores de verificación

| Nivel objetivo | Coste original | Coste activo |
|---:|---:|---:|
| 2 | 673 | 606 |
| 12 | 847 | 762 |
| 13 | 1,039 | 935 |
| 100 | 60,265 | 54,239 |
| 225 | 405,590 | 365,031 |

| Nivel acumulado | Coste activo acumulado |
|---:|---:|
| 50 | 236,243 |
| 100 | 1,798,131 |
| 225 | 24,405,191 |
| 752 | 1,860,383,824 |
| 753 | 1,869,701,367 |

El Espadachín Mágico alcanza nivel máximo 752; Guerrero y Segador alcanzan 753. La diferencia procede del total de atributos iniciales, no de una curva de coste distinta.

## 5. Balance aún por validar

El coste de progresión queda fijado por esta política, pero el tiempo real depende de ingresos netos. El objetivo de nivel 100 en 40–60 horas mediante enemigos normales y especiales exige alrededor de 29,969–44,953 Almas netas por hora hasta nivel 100. Esto debe validarse con recompensas de enemigos, duración y ritmo real de encuentros; no se debe alterar esta curva para compensar tasas de ingreso no medidas.

La propuesta de descuento variable F(x) de progression-curve-rebalance.md queda supersedida y no forma parte del baseline activo.
