# Balance matemático de atributos y estadísticas derivadas — v1.0

**Proyecto:** Mythical Exodus  
**Estado:** baseline matemático de diseño consolidado; simulación analítica superada; integración y validación en runtime pendientes.  
**Fecha:** 2026-12-09  
**Autoridad funcional:** `derived-statistics-authoritative-matrix.md`, `combat-design-decisions.md` y decisiones de combate posteriores.  
**Propósito:** cerrar presupuestos, límites y fórmulas de las estadísticas derivadas sin alterar la matriz de atributos ni duplicar cálculos que ya tienen una autoridad implementada.

> Esta especificación sustituye como perfil de balance activo a los presupuestos preliminares dispersos en conversaciones y a los ejemplos no aprobados de los documentos históricos. No sustituye la matriz autoritativa, el cálculo ofensivo v1.0, las reglas de combate aprobadas ni la escala independiente de enemigos.

## 1. Decisiones y límites que esta versión conserva

- Ocho atributos del jugador: Vitalidad, Fuerza, Agilidad, Resistencia, Voluntad, Ruptura, Destreza y Armonía.
- Rango de atributos del jugador: 1–99 en personajes jugables; 0 se conserva como origen matemático de los valores base.
- Las relaciones Principal/Secundaria son exactamente las de la matriz autoritativa. No se añade ni elimina ninguna relación.
- Vitalidad máxima del jugador: **500–5.000 PV**. Los 5.000 PV son el máximo cuando los ocho atributos alcanzan 99.
- Poder físico básico: 25 antes de arma, movimiento y escalado.
- Postura máxima base: 100.
- Recuperación de Postura: tasa normal de 5–8 % de Postura máxima por segundo; bajo presión, tasa fija de 0,5 %/s sin bonificaciones de atributos. Ambas aplican la penalización por Vitalidad y continuidad temporal de COMBAT-001.
- Capacidad de carga base: 60 unidades.
- Aura, Maná y Prana parten de 0 en el origen matemático y no se regeneran pasivamente.
- No existe una estadística ni barra de resistencia física.
- La absorción ordinaria por tipo no puede superar el 60 %. Esta versión aplica el límite al conjunto de resistencia porcentual y absorción ordinaria para evitar mitigación acumulada superior al límite.
- El cálculo ofensivo v1.0 y sus curvas, el bono universal de Voluntad (+15 % máximo), el límite de coeficientes directos (0,75), el máximo de 400 de potencia física de arma +10, el máximo de 300 para componentes secundarios de daño +10 y el límite de 2.500 por golpe normal permanecen bajo sus documentos/servicios actuales.
- Las estadísticas de enemigos, jefes y colosos se configuran por arquetipo y zona; no heredan el máximo de 5.000 PV del jugador.

## 2. Arquitectura matemática

Cada relación atributo→estadística tiene cuatro datos independientes:

1. Atributo de origen.
2. Categoría Principal o Secundaria de la matriz.
3. Presupuesto máximo de contribución para esa relación.
4. Curva normalizada y operación/unidad de destino.

Para estadísticas aditivas:

`S = S_0 + Σ(B_i × F(A_i))`

- `S0`: valor base.
- `Bi`: contribución máxima de esa relación concreta.
- `F(Ai)`: curva normalizada del atributo.
- No se normalizan conjuntamente las contribuciones principales y secundarias.
- Principal/Secundaria expresa jerarquía funcional; no impone una proporción universal como 10:1 o 4:1.
- Para porcentajes, multiplicadores, probabilidades y magnitudes espaciales se usa la operación indicada en la ficha de cada estadística, no una suma indiscriminada.
- Los cálculos conservan precisión decimal; se redondea solo al aplicar el valor persistente, al entero más cercano con mitades alejándose de cero. Los multiplicadores, porcentajes y tiempos conservan precisión suficiente para la simulación.

## 3. Curva de crecimiento v1.0

Se adopta como perfil común de referencia la curva continua de cinco tramos ya simulada en `derived-statistics-curve-proposal-and-simulation.md`. Los presupuestos son específicos por estadística; esta curva solo determina qué fracción de cada presupuesto aporta un atributo.

| Tramo | Intervalo | Peso marginal |
|---|---:|---:|
| 1 | 0–10 | 1,00 |
| 2 | 10–30 | 0,75 |
| 3 | 30–60 | 0,45 |
| 4 | 60–80 | 0,25 |
| 5 | 80–99 | 0,10 |

`W = 10(1) + 20(0,75) + 30(0,45) + 20(0,25) + 19(0,10) = 45,4`.

[
F(A)=\frac{1}{45.4}\sum_{k=1}^{5}w_k\,\max(0,\min(A,e_k)-b_k)
]

con `w=[1; 0,75; 0,45; 0,25; 0,10]`, `b=[0;10;30;60;80]` y `e=[10;30;60;80;99]`.

| Atributo | F(A) |
|---:|---:|
| 0 | 0,00 % |
| 1 | 2,20 % |
| 4 | 8,81 % |
| 5 | 11,01 % |
| 6 | 13,22 % |
| 10 | 22,03 % |
| 20 | 38,55 % |
| 30 | 55,07 % |
| 40 | 64,98 % |
| 50 | 74,89 % |
| 60 | 84,80 % |
| 70 | 90,31 % |
| 80 | 95,81 % |
| 90 | 98,02 % |
| 99 | 100,00 % |

La curva es continua, monótona, acotada en [0,1] y de rendimiento marginal decreciente en cada tramo. Se conserva el versionado independiente de `AttributeScalingCurveSet.Version1`; esta curva no reemplaza ni modifica el escalado ofensivo existente.

## 4. Vitalidad máxima

Matriz: Vitalidad Principal; los otros siete atributos Secundarios.

[
HP_{max}=500+3600F(Vit)+\frac{900}{7}\sum_{a\in\{Fue,Agi,Res,Vol,Rup,Des,Arm\}}F(a)
]

| Caso | Vitalidad máxima |
|---|---:|
| Ocho atributos en 0 | 500 PV |
| Vitalidad 99; demás 0 | 4.100 PV |
| Vitalidad 0; siete secundarios 99 | 1.400 PV |
| Ocho atributos 99 | **5.000 PV** |

La especialización en Vitalidad aporta cuatro veces el presupuesto conjunto de los siete atributos secundarios (3.600 frente a 900). Ningún secundario aislado sustituye a Vitalidad. El máximo de 5.000 PV corresponde al jugador; no limita enemigos ni jefes.

## 5. Reservas energéticas

Las tres reservas son independientes y no se regeneran pasivamente.

| Reserva | Fórmula | Máximo |
|---|---|---:|
| Aura | `1000 F(Vitalidad) + 250 F(Fuerza)` | 1.250 |
| Maná | `1000 F(Armonía) + 250 F(Voluntad)` | 1.250 |
| Prana | `1000 F(Agilidad) + 250 F(Destreza)` | 1.250 |

El atributo principal aporta 1.000 unidades y el secundario 250. Aumentar el máximo no rellena automáticamente la reserva actual.

Energías superiores, cuando la especialización correspondiente haya sido desbloqueada mediante su misión:

- Energía natural: `(Aura máxima + Maná máximo) / 4`.
- Poder astral: `(Maná máximo + Prana máximo) / 4`.
- Energía abisal: `(Prana máximo + Aura máxima) / 4`.

Máximo de cada energía superior: 625 unidades cuando ambas reservas que la componen están al máximo.

## 6. Postura y defensa estructural

### 6.1 Postura máxima

Matriz: Vitalidad Principal; Resistencia Secundaria.

`PosturaMax = 100 + 140 F(Vitalidad) + 35 F(Resistencia)`

Máximo: **275 puntos**. La capacidad de Postura es independiente de Vitalidad y de cualquier barra de resistencia física.

### 6.2 Recuperación de Postura

Matriz: Vitalidad Principal; Agilidad Secundaria.

`TasaNormal = 5 %/s + 2,4 %/s × F(Vitalidad) + 0,6 %/s × F(Agilidad)`

Rango normal: 5–8 % de Postura máxima por segundo. Bajo presión se aplica una tasa fija de 0,5 %/s, sin bonificaciones de atributos. Ambas tasas se multiplican por la curva continua de Vitalidad inferior al 80 %, según COMBAT-001 y `posture-pressure-and-recovery.md`; no se vuelve a implementar aquí.

### 6.3 Estabilidad postural

Matriz: Vitalidad Principal; Fuerza y Destreza Secundarias.

`Estabilidad = 100 + 60 F(Vitalidad) + 20 F(Fuerza) + 20 F(Destreza)`

Rango: índice estructural 100–200. No es porcentaje ni Postura adicional. Se entrega como `S_t` al Modelo de Resonancia del Impacto; con el perfil de referencia, el máximo de atributo duplica el índice de estabilidad. La respuesta no concede invulnerabilidad ni evita la detección física del impacto.

### 6.4 Resistencia a la ruptura de Postura

Matriz: Vitalidad Secundaria.

`ReducciónPosturaBloqueada = 10 % × F(Vitalidad) + 5 % × F(Fuerza)`

Esta contribución se aplica **solo** a la presión postural física que ya fue asignada al receptor por el Modelo de Resonancia del Impacto, después de la respuesta estructural de Estabilidad. No modifica el daño directo a Vitalidad ni la conversión proporcional COMBAT-007; tampoco modifica la Postura máxima. Máximo: 15 % de reducción de la presión bloqueada. La separación permite que Estabilidad modele la respuesta estructural y que esta estadística represente la tolerancia final del receptor, sin alterar la regla 1:1 de daño directo a Vitalidad→Postura.

### 6.5 Potencia de ruptura

Matriz: Ruptura y Destreza Principales; Fuerza Secundaria.

`RupturaRating = 100 + 100 F(Ruptura) + 50 F(Destreza) + 25 F(Fuerza)`

Rango: 100–275. El valor 100 es la referencia neutral. Se utiliza como `R_a` en el Modelo de Resonancia del Impacto; los perfiles de enemigo usan sus propias referencias y ratings. No se suma directamente al daño a Vitalidad.

La presión bloqueada mantiene el modelo logarítmico y la respuesta estructural no lineal documentados en `posture-impact-resonance-model.md`. La presente especificación solo proporciona la política derivada para sus entradas.

## 7. Estadísticas ofensivas

### 7.1 Poder de ataque físico y elemental

No se crea una segunda fórmula aditiva para el poder de ataque. La autoridad es `OffensiveDamageCalculator` y `offensive-damage-calculation.md`:

- Potencia física básica de referencia: 25.
- Fuerza, Destreza y Armonía participan como coeficientes directos únicamente cuando el componente/arma/Arte los declara.
- Voluntad aplica el multiplicador universal v1.0 `1 + 0,15 × F(Voluntad)`, máximo ×1,15, una sola vez.
- La suma de coeficientes directos por componente no supera 0,75.
- Armas +10: máximo 400 de potencia física antes del escalado; componentes secundarios de daño sumados: máximo 300.
- Golpe normal del jugador: daño final postmitigación limitado a 2.500 por impacto. Artes, ejecuciones, daño periódico y ataques enemigos siguen sus reglas específicas.
- El daño de Vitalidad no aumenta presión postural por Voluntad; COMBAT-007 conserva su propia conversión.

La matriz declara Voluntad Principal para poder físico y elemental. Su contribución queda representada por el multiplicador universal existente, no por un bono aditivo paralelo. Esto evita doble contabilización. Armonía participa en componentes elementales cuando el contenido declara su coeficiente; no se añade un bono elemental global oculto.

### 7.2 Poder de ataque crítico

Matriz: Fuerza, Voluntad y Ruptura Principales.

`MultiplicadorCritico = 1,50 + 0,50 × (F(Fuerza)+F(Voluntad)+F(Ruptura))/3`

Rango: ×1,50–×2,00. Es potencia del golpe crítico, no probabilidad de crítico. La probabilidad crítica continúa en la política de críticos del modelo de combate y no se duplica con esta estadística.

### 7.3 Potencia de contraataque

Matriz: Fuerza, Voluntad y Ruptura Principales.

`MultiplicadorContraataque = 1,25 + 0,75 × (F(Fuerza)+F(Voluntad)+F(Ruptura))/3`

Rango: ×1,25–×2,00. Solo se aplica a una respuesta contextual autorizada por la definición del ataque; no convierte el contraataque en respuesta universal. Se respetan el límite de 2.500 de golpe normal cuando la acción esté clasificada como golpe normal y los presupuestos propios de Artes cuando corresponda.

### 7.4 Precisión de ataques

Matriz: Ruptura y Destreza Principales.

`FactorPrecision = 1 + 0,15 F(Ruptura) + 0,15 F(Destreza)`

Rango: ×1,00–×1,30 sobre la precisión de apuntado/dispersión definida por el contenido. No altera hitboxes, alcance, colisiones ni convierte un ataque fallido en impacto. En ataques cuerpo a cuerpo resueltos por geometría exacta no modifica retroactivamente el contacto.

## 8. Defensa, resistencia y absorción

Las tres capas se conservan separadas: defensa plana, resistencia porcentual y absorción porcentual. Vulnerabilidad e inmunidad siguen siendo etapas explícitas del pipeline.

### 8.1 Defensa plana física

Matriz: Vitalidad Principal; Fuerza y Resistencia Secundarias.

`DefensaFisica = 100 F(Vitalidad) + 25 F(Fuerza) + 25 F(Resistencia)`

Rango derivado: 0–150 puntos.

### 8.2 Defensa plana elemental

Para cada uno de los cinco elementos (fuego, hielo, electricidad, luz y oscuridad), la matriz establece Vitalidad, Resistencia y Armonía como influencias Secundarias.

`DefensaElemental = 20 F(Vitalidad) + 20 F(Resistencia) + 20 F(Armonía)`

Rango derivado: 0–60 puntos por elemento. Ninguna de estas tres relaciones se convierte artificialmente en Principal.

### 8.3 Resistencia porcentual

Se conserva la implementación v1.0: Resistencia aporta como máximo 20 % por tipo mediante su curva ofensiva/defensiva vigente; equipo y estados se componen en el perfil. El límite total de resistencia ordinaria por tipo continúa siendo 60 %, según el perfil de contenido y los benchmarks.

### 8.4 Absorción física y elemental

Matriz física: Vitalidad y Resistencia Principales.

`AbsorcionFisica = 15 % F(Vitalidad) + 15 % F(Resistencia)`

Matriz elemental: Resistencia y Armonía Principales; Vitalidad Secundaria.

`AbsorcionElemental = 12,5 % F(Resistencia) + 12,5 % F(Armonía) + 5 % F(Vitalidad)`

Rango derivado: 0–30 % por tipo. Equipo, estados y efectos pueden aportar absorción adicional, pero la absorción ordinaria total por tipo nunca supera 60 %.

### 8.5 Composición y límite común

Para impedir que resistencia y absorción se acumulen y excedan el techo de mitigación ordinaria:

`MitigacionOrdinaria = min(0,60; max(0; ResistenciaTotal + AbsorcionTotal))`

`Daño = max(0; Potencia - DefensaPlana) × (1 - MitigacionOrdinaria) × MultiplicadorVulnerabilidad`

La inmunidad explícita sigue siendo una regla separada. La vulnerabilidad se aplica una sola vez. Este límite común es más estricto que aplicar dos topes independientes y mantiene el máximo de mitigación ordinaria en 60 % por tipo de daño.

## 9. Estados alterados

Las resistencias reducen la acumulación recibida; las estadísticas de acumulación aumentan la acumulación que aplica el atacante. Son canales independientes.

### 9.1 Ratings derivados

| Estadística | Fórmula | Máximo |
|---|---|---:|
| Resistencia al veneno | `100 F(Resistencia) + 50 F(Voluntad) + 25 F(Vitalidad)` | 175 |
| Resistencia al sangrado | `75 F(Resistencia) + 50 F(Voluntad) + 25 F(Vitalidad) + 25 F(Fuerza)` | 175 |
| Resistencia al congelamiento | `125 F(Resistencia) + 50 F(Agilidad)` | 175 |
| Acumulación de veneno | `75 F(Resistencia) + 75 F(Voluntad) + 25 F(Vitalidad)` | 175 |
| Acumulación de sangrado | `60 F(Resistencia) + 60 F(Voluntad) + 30 F(Fuerza) + 25 F(Vitalidad)` | 175 |
| Acumulación de congelamiento | `125 F(Resistencia) + 50 F(Agilidad)` | 175 |

Las relaciones principales/secundarias respetan la matriz. Los presupuestos se eligen para que cada rating tenga una escala común 0–175 y no permita inmunidad por atributos.

### 9.2 Conversión del rating a efecto

- Buildup recibido: `B_recibido = B_base × 200 / (200 + ResistenciaRating)`. En el rating máximo, el objetivo recibe el 53,33 % de la acumulación base; nunca se vuelve inmune por atributos.
- Buildup aplicado: `B_aplicado = B_base × (1 + AcumulacionRating / 175)`. En el rating máximo, aplica ×2.
- Umbral base, decaimiento, duración, daño y control pertenecen al perfil del estado/objetivo; estos ratings no los reemplazan.
- Inmunidades de contenido siguen siendo explícitas.
- El daño periódico de estados no genera presión de Postura automáticamente.

## 10. Movilidad y ejecución de acciones

Velocidad y distancia son estadísticas distintas. La esquiva continúa sin i-frames; el movimiento real debe sacar al personaje de la geometría del ataque.

| Estadística | Matriz | Fórmula | Rango |
|---|---|---|---:|
| Velocidad de movimiento | Agilidad Principal | `4,0 m/s × (1 + 0,25 F(Agilidad))` | 4,0–5,0 m/s |
| Velocidad de carrera | Agilidad Principal | `6,5 m/s × (1 + 0,25 F(Agilidad))` | 6,5–8,125 m/s |
| Velocidad de esquiva | Agilidad Principal | `7,0 m/s × (1 + 0,20 F(Agilidad) + 0,10 F(Ruptura))` | 7,0–9,1 m/s |
| Distancia de esquiva | Agilidad y Ruptura Principales | `2,5 m + 0,6 F(Agilidad) + 0,4 F(Ruptura)` | 2,5–3,5 m |
| Velocidad de salto | Agilidad Principal | `4,95 m/s × (1 + 0,20 F(Agilidad))` | 4,95–5,94 m/s |
| Altura de salto | Agilidad Principal | `V_salto² / (2 × 9,81 m/s²)` | 1,25–1,80 m |

No se añade una estadística independiente de distancia de salto porque no está en la matriz autoritativa. El alcance horizontal del salto se deriva del movimiento y de las condiciones físicas/animación del salto, no de una relación de atributo inventada.

### 10.1 Velocidad de ataque

Se conserva la distribución de la conversación histórica, con Fuerza y Destreza en sus posiciones corregidas:

`VelocidadAtaque = 1 + 0,25 F(Agilidad) + 0,10 F(Fuerza) + 0,15 F(Destreza)`

Rango: ×1,00–×1,50. El tiempo de cada fase afectada es `T_final = T_base / VelocidadAtaque`. Afecta Startup, Active, Recovery y las ventanas de cancelación que estén permitidas dentro de Startup y Active. No permite cancelar durante Recovery.

### 10.2 Velocidad de lanzamiento de Artes y recuperación de acciones

Ambas usan la relación Agilidad Principal y Destreza Secundaria:

`VelocidadArtes = 1 + 0,30 F(Agilidad) + 0,20 F(Destreza)`

`VelocidadRecuperacionAcciones = 1 + 0,30 F(Agilidad) + 0,20 F(Destreza)`

Rango: ×1,00–×1,50. La primera reduce el tiempo de lanzamiento. La segunda amplía las ventanas de entrada de bloqueo normal/perfecto; no ralentiza animaciones, no alarga bloqueos ni retrasa ataques enemigos.

## 11. Carga y equipamiento

### 11.1 Capacidad máxima total

Matriz: Fuerza y Voluntad Principales.

`CargaMaxima = 60 + 45 F(Fuerza) + 45 F(Voluntad)`

Rango: 60–150 unidades. El peso real de cada objeto no cambia con los atributos.

### 11.2 Límites por categoría

Matriz: Fuerza Principal en cada categoría.

| Categoría | Fórmula | Rango |
|---|---|---:|
| Armas | `25 + 40 F(Fuerza)` | 25–65 |
| Armaduras | `30 + 40 F(Fuerza)` | 30–70 |
| Accesorios | `15 + 20 F(Fuerza)` | 15–35 |

Los límites por categoría y el límite total se aplican simultáneamente. La suma de límites por categoría puede superar la capacidad total: el peso equipado debe satisfacer todos los límites, no solo uno.

### 11.3 Umbrales y penalizaciones de carga

`CargaRelativa = PesoEquipado / CargaMaxima`.

| Carga relativa | Estado | Penalización |
|---|---|---|
| 0–30 % | Ligera | Sin penalización |
| >30–70 % | Media | Interpolación lineal hasta −5 % de velocidad de movimiento/carrera y −5 % de distancia de esquiva |
| >70–100 % | Pesada | Interpolación lineal desde la penalización anterior hasta −15 % de movimiento, −20 % de carrera y −20 % de distancia de esquiva |
| >100 % | Sobrecarga | No puede correr, esquivar ni saltar; movimiento a 65 % de la velocidad de movimiento derivada |

La carga no reduce directamente el daño, defensa numérica, absorción, potencia de Artes ni velocidad de ataque. El equipo puede tener efectos propios declarados por sus datos.

## 12. Artes y efectos especiales

| Estadística | Matriz | Fórmula | Rango |
|---|---|---|---:|
| Potencia de Artes | Fuerza, Voluntad y Armonía Principales | `1 + 0,20 F(Fuerza) + 0,20 F(Armonía)`; Voluntad se aplica mediante el bono universal v1.0 de daño | ×1,00–×1,40 antes de Voluntad |
| Eficacia de Artes | Destreza Principal | `CosteEnergia = CosteBase × (1 - 0,20 F(Destreza))` | 100–80 % del coste base |
| Potencia de efectos especiales | Voluntad y Armonía Principales | `1 + 0,25 F(Voluntad) + 0,25 F(Armonía)` | ×1,00–×1,50 |
| Duración de efectos aplicados | Voluntad y Armonía Principales | `1 + 0,25 F(Voluntad) + 0,25 F(Armonía)` | ×1,00–×1,50 |

La eficacia de Artes reduce el coste energético, no aumenta simultáneamente el daño. Voluntad no se duplica dentro de la potencia de Artes: su contribución al daño se realiza una sola vez mediante el multiplicador universal. Los límites de duración de cada efecto siguen siendo datos de contenido.

Voluntad también reduce la duración de estados negativos recibidos, como establece el modelo de combate: `DuracionNegativaRecibida = DuracionBase × (1 - 0,20 F(Voluntad))`, antes de otros modificadores explícitos. La reducción máxima por Voluntad es 20 % y nunca deja la duración por debajo del 80 % de su valor base. No se usa el multiplicador de duración de efectos aplicados para acortar estados recibidos.

## 13. Exploración, descubrimiento y recolección

Las tres estadísticas reciben influencia Secundaria de los ocho atributos. Para evitar que ocho influencias secundarias conviertan la exploración en una estrategia dominante de inversión, se utiliza la media normalizada:

`G_exploracion = (Σ F(A_i)) / 8`.

| Estadística | Fórmula | Límite |
|---|---|---:|
| Descubrimiento de objetos | `1 + 0,20 × G_exploracion` | +20 % |
| Probabilidad de obtener materiales | `P_final = min(1, P_base × (1 + 0,15 × G_exploracion))` | +15 % relativo |
| Eficacia de recolección | `1 + 0,20 × G_exploracion` | +20 % |

Estos bonos no crean materiales, no garantizan objetos raros y no generan Almas por recolectar o fabricar. Los umbrales, rarezas y probabilidades base siguen siendo responsabilidad de los datos de contenido.

## 14. Simulación analítica

### 14.1 Distribuciones iniciales de clase

Se aplicó la curva v1.0 y las fórmulas de esta especificación a las distribuciones iniciales documentadas.

| Clase | PV máx. | Aura | Maná | Prana | Postura máx. | Recuperación normal |
|---|---:|---:|---:|---:|---:|---:|
| Espadachín Mágico | 998 | 143 | 154 | 143 | 118,5 | 5,33 %/s |
| Guerrero | 1.072 | 165 | 116 | 110 | 123,1 | 5,37 %/s |
| Segador | 919 | 110 | 143 | 160 | 115,4 | 5,29 %/s |

Las diferencias iniciales conservan identidad sin separar las clases en fórmulas incompatibles. Las reservas iniciales son modestas y crecen con sus atributos relevantes.

### 14.2 Construcciones de control

| Construcción | PV máx. | Postura máx. | Recuperación | Reserva especializada | Capacidad carga |
|---|---:|---:|---:|---:|---:|
| Equilibrada: todos 50 | 3.870 | 231,1 | 7,25 %/s | 936 en cada energía básica | 127,4 |
| Vitalidad 99; resto 1 | 4.120 | 240,8 | 7,41 %/s | Aura 1.006 | 62,0 |
| Fuerza 99; resto 1 | 725 | 103,9 | 5,07 %/s | Aura 272 | 106,0 |
| Agilidad 99; resto 1 | 725 | 103,9 | 5,65 %/s | Prana 1.006 | 62,0 |
| Voluntad 99; resto 1 | 725 | 103,9 | 5,07 %/s | Maná 272 | 106,0 |
| Ocho atributos 99 | **5.000** | 275 | 8,00 %/s | 1.250 en cada energía básica | 150 |

La construcción equilibrada alcanza 77,4 % del máximo de Vitalidad, pero no obtiene máximos de movilidad, daño, carga o energía por especialización. Las construcciones especializadas obtienen su salida característica sin recibir automáticamente los beneficios de las demás.

### 14.3 Límites de todas las fórmulas

Se comprobaron los extremos de atributo 0 y 99 y las combinaciones de influencia de cada estadística:

- Vitalidad máxima: 500–5.000 PV.
- Aura/Maná/Prana: 0–1.250.
- Energías superiores: 0–625.
- Postura máxima: 100–275.
- Recuperación normal: 5–8 %/s.
- Estabilidad: 100–200.
- Rating de Ruptura: 100–275.
- Defensa física derivada: 0–150.
- Defensa elemental derivada: 0–60.
- Absorción derivada: 0–30 % por tipo.
- Mitigación ordinaria combinada: nunca superior a 60 % por tipo.
- Ratings de resistencia/acumulación: 0–175.
- Velocidad de ataque, Artes y recuperación de acciones: 1,00–1,50.
- Capacidad de carga total: 60–150.
- Multiplicador de crítico y contraataque: nunca superior a ×2,00.
- Potencia de Artes antes de Voluntad: nunca superior a ×1,40.
- Potencia/duración de efectos: nunca superior a ×1,50.
- Bonos de exploración: dentro de sus límites declarados.

### 14.4 Compatibilidad con encuentros

Se contrastó la escala de jugador con los presupuestos de `combat-encounter-benchmarks.md`. Se eligieron perfiles representativos dentro de los rangos ya documentados:

| Encuentro de referencia | PV enemigo | DPS efectivo de referencia | Tiempo estimado |
|---|---:|---:|---:|
| Normal ligero | 800 | 65 | 12,3 s |
| Normal estándar | 1.800 | 75 | 24,0 s |
| Normal pesado | 3.500 | 85 | 41,2 s |
| Resistente menor | 8.000 | 90 | 88,9 s |
| Élite | 15.000 | 100 | 150 s |
| Jefe principal | 40.000 | 150 | 266,7 s |
| Jefe final | 50.000 | 125 | 400 s |

Los tiempos caen dentro de los objetivos de sus arquetipos. El jefe final usa 50.000 PV, dentro del rango de 45.000–70.000 PV, y 400 segundos, dentro del objetivo de 240–420 segundos. Se evita usar simultáneamente el extremo superior de Vitalidad y el extremo inferior de DPS, combinación que excedería el objetivo temporal.

El daño recibido de ataques enemigos continúa expresándose como porcentaje de la Vitalidad de referencia: un ataque ligero de 6–10 % representa 55–107 PV para las clases iniciales y 300–500 PV para un jugador con 5.000 PV. No se impone una cantidad absoluta que vuelva triviales o letales los mismos ataques en todas las etapas.

### 14.5 Pruebas de propiedades

Se ejecutó un barrido determinista de **20.256 configuraciones**: las 256 combinaciones extremas binarias (cada atributo en 0 o 99) y 20.000 combinaciones pseudoaleatorias con semilla fija 20261209. Se evaluaron todas las salidas de la política en cada configuración. La simulación analítica comprobó:

1. Continuidad y monotonía de la curva en 10, 30, 60 y 80.
2. F(0)=0 y F(99)=1.
3. Todos los presupuestos llegan exactamente a sus máximos declarados.
4. Vitalidad alcanza exactamente 5.000 PV cuando los ocho atributos están en 99.
5. Las influencias secundarias de Vitalidad no superan el presupuesto principal.
6. Ninguna mitigación ordinaria supera el 60 % por tipo.
7. Ninguna resistencia a estados por atributos produce inmunidad.
8. Los multiplicadores no superan sus límites.
9. Las clases iniciales producen valores finitos, positivos y diferenciados.
10. Las referencias de encuentros seleccionadas cumplen sus ventanas temporales.
11. Los ratings de resistencia y acumulación permanecen entre 0 y 175; los factores de movimiento, carga, Artes y efectos permanecen dentro de los rangos documentados.
12. La curva y todas las fórmulas evaluadas producen valores finitos, no negativos donde corresponde y dentro de sus límites declarados.
13. Doce combinaciones de estrés de resistencia y absorción (incluidos ambos valores en sus máximos de equipo/estado) respetan el límite combinado del 60 %.
14. Los multiplicadores de resistencia y acumulación de estados permanecen respectivamente entre 0,5333–1,00 y ×1,00–×2,00.

**Resultado:** las 20.256 configuraciones pasan las aserciones de rango; además, los siete encuentros representativos quedan dentro de las bandas temporales de sus arquetipos. Esto valida la coherencia matemática y los escenarios seleccionados, pero no equivale a una prueba de runtime, Monte Carlo, prueba de juego ni validación de todas las combinaciones de equipo, armas, Artes, enemigos y estados.

## 15. Autoridades y prevención de doble contabilización

| Salida | Autoridad única |
|---|---|
| Curva de estadísticas derivadas | Este documento, perfil `DerivedStatsCurve.V1` |
| Relaciones Principal/Secundaria | `derived-statistics-authoritative-matrix.md` |
| Daño físico/elemental y Voluntad universal | `OffensiveDamageCalculator` v1.0 |
| Defensa plana/resistencia/vulnerabilidad | `DefensiveDamageCalculator`, ampliado con absorción derivada según sección 8 |
| Potencial de presión bloqueada | `ImpactResonanceCalculator` |
| Conversión daño directo Vitalidad→Postura | COMBAT-007 / `VitalityPostureConversionCalculator` |
| Recuperación de Postura | COMBAT-001 / `PostureRecoveryCalculator` |
| Escala de Vitalidad y duración de encuentros | `combat-encounter-benchmarks.md` |

Reglas:
- Voluntad no se aplica dos veces al mismo componente ofensivo.
- Daño directo a Vitalidad se convierte a Postura solo mediante COMBAT-007.
- El daño físico bloqueado usa Resonancia; no vuelve a entrar en la conversión de Vitalidad.
- Estabilidad y resistencia a ruptura tienen etapas separadas.
- Defensa plana, resistencia y absorción se calculan por tipo de daño y una sola vez.
- La curva ofensiva v1.0 no se reemplaza por la curva derivada v1.0.

## 16. Estado de implementación y siguientes tareas

**Completado en la fase de balance:** reconstrucción de la matriz y decisiones de referencia; selección de presupuestos y límites; definición de fórmulas; simulación analítica de extremos, clases iniciales, construcciones especializadas/equilibradas y encuentros representativos; documentación de autoridades para evitar doble contabilización.

**Implementación iniciada:** el calculador central puro y sus pruebas unitarias están desarrollados en la rama `feature/derived-statistics-calculator-v1`. La implementación se describe en [derived-statistics-implementation-v1.md](derived-statistics-implementation-v1.md). El pipeline de integración continua está verificando el código; los consumidores todavía no han sido migrados.

**No se considera completado:** integración de estadísticas con recursos, ofensiva, defensa, Resonancia, movimiento, carga, Artes, estados alterados y exploración; pruebas de integración; simulación de encuentros con equipamiento y contenido completo; playtest.

Siguiente fase técnica:
1. Completar Build y Test del calculador central en CI y corregir cualquier divergencia.
2. Integrar defensa plana y absorción con el calculador defensivo, conservando el límite común del 60 %.
3. Conectar Vitalidad máxima, Postura máxima y recuperación derivada a los recursos y al sistema temporal.
4. Conectar Estabilidad, resistencia a ruptura y potencia de ruptura con Resonancia y el proceso de ejecución, sin duplicar responsabilidades.
5. Integrar movilidad, carga, Artes, estados alterados y exploración.
6. Añadir pruebas de integración para jugador, enemigo normal, élite y jefe.
7. Recalibrar únicamente presupuestos/curvas si las pruebas revelan problemas; no alterar la matriz sin una decisión de diseño.

