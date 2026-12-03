# Escala de combate, daño de armas y diseño de enemigos

**Proyecto:** Mythical Exodus  
**Estado:** especificación de balance inicial consolidada para simulación. Los límites de armamento indicados como decisión del jugador son normativos; los demás valores de este documento son parámetros de diseño asignados para cerrar una primera versión comprobable y podrán ajustarse mediante pruebas.  
**Fecha:** 2026-12-03

## 1. Objetivo y principios

Este documento fija una escala coherente para que el jugador pueda enfrentarse a enemigos con decenas de miles de puntos de Vitalidad sin convertir el daño de las armas en cifras descontroladas. El reto debe proceder de la combinación de Vitalidad, Postura, defensas, absorciones, resistencias, vulnerabilidades, velocidad, alcance, patrones y ventanas de castigo.

Principios:

1. Las estadísticas del jugador y las de los enemigos se calculan por sistemas separados.
2. El daño del arma, el escalado por atributos y los modificadores de combate son capas distintas.
3. Los valores máximos de daño de arma no incluyen escalado por atributos.
4. La velocidad de ataque no se utiliza como sustituto del daño por golpe: ambas variables se balancean por separado.
5. Un enemigo con mucha Vitalidad también debe ofrecer oportunidades de romper Postura y ejecutar; no será simplemente una esponja de daño.
6. Las resistencias no deben anular por completo una categoría de construcción. Toda resistencia ordinaria tendrá un límite.
7. Las cifras propuestas se validarán con simulaciones de personajes iniciales, especializados y avanzados, además de pruebas de combate real.

## 2. Límites normativos del daño de armas

### 2.1 Daño máximo sin escalado

| Canal de daño del arma | Máximo a +10, antes de escalado |
|---|---:|
| Físico | **400** |
| Cada canal de daño secundario aplicable | **300** |

El máximo físico de 400 corresponde al arma de mayor daño físico del catálogo cuando alcanza la mejora +10. No significa que todas las armas físicas deban alcanzar 400. Las armas rápidas, técnicas o con utilidades especiales tendrán valores inferiores.

El límite de 300 se aplica al valor base de cada canal secundario de daño del arma a +10, antes del escalado por atributos. Los canales secundarios pueden incluir fuego, hielo, electricidad, luz, oscuridad, veneno o sangrado, según el arma. El límite no implica que todas las armas deban tener todos esos canales.

Estos límites son daño de arma, no daño final por impacto. El daño final puede ser mayor por escalado de atributos, ventajas de tipo, contraataques, Artes y estados, siempre sujeto a los límites de multiplicadores definidos en este documento.

### 2.2 Progresión de mejora +0 a +10

Se adopta una progresión lineal de referencia para el multiplicador de mejora:

\[
U(n)=0.60+0.04n,\qquad 0\le n\le10
\]

\[
D_{arma,n}=D_{arma,+10}\cdot U(n)
\]

| Mejora | Multiplicador | Arma física de referencia (máx. 400) | Canal secundario (máx. 300) |
|---:|---:|---:|---:|
| +0 | 0,60 | 240 | 180 |
| +1 | 0,64 | 256 | 192 |
| +2 | 0,68 | 272 | 204 |
| +3 | 0,72 | 288 | 216 |
| +4 | 0,76 | 304 | 228 |
| +5 | 0,80 | 320 | 240 |
| +6 | 0,84 | 336 | 252 |
| +7 | 0,88 | 352 | 264 |
| +8 | 0,92 | 368 | 276 |
| +9 | 0,96 | 384 | 288 |
| +10 | 1,00 | **400** | **300** |

Esta tabla representa el arma que alcanza el techo de su categoría. Las armas de menor potencia utilizan el mismo multiplicador aplicado a su propio valor máximo de diseño.

## 3. Escalado por atributos

El daño base del arma no debe confundirse con el escalado. Se propone que el escalado máximo acumulado de atributos añada hasta un 75 % del daño base del canal correspondiente, antes de los modificadores de combate.

\[
D_{escalado}=D_{arma}\cdot(1+B_A)
\]

Donde:
- \(D_{arma}\) es el daño del arma después de su mejora.
- \(B_A\) es la bonificación combinada de los atributos que escalan ese canal.
- \(0\le B_A\le0.75\) como límite inicial de balance.

Por tanto, los techos de referencia con atributos al máximo, antes de ventajas, defensas y otros modificadores, son:
- Físico: 400 × 1,75 = **700**.
- Secundario: 300 × 1,75 = **525**.

El límite de 75 % es un presupuesto de escalado, no una ponderación 10:1 entre atributos. Se distribuye entre los atributos que figuren en la matriz oficial de influencias, respetando Principal/Secundaria. La contribución de cada atributo debe seguir la curva especializada del modelo de estadísticas. No se debe inventar una relación nueva para un arma: el daño físico utiliza las influencias de Poder de ataque físico; cada daño elemental utiliza las influencias de su poder de ataque correspondiente.

La bonificación de atributos se calcula antes de los multiplicadores situacionales. El presupuesto se comparte entre los atributos que influyen en la estadística; no se concede el 75 % completo por cada atributo.

## 4. Fórmula completa de daño

Para un impacto de un único canal:

\[
D_{final}=D_{arma}\cdot(1+B_A)\cdot M_{acción}\cdot M_{tipo}\cdot M_{estado}\cdot M_{defensa}\cdot M_{absorción}
\]

Aplicación recomendada en este orden:

1. Daño de arma tras mejora.
2. Escalado de atributos.
3. Multiplicador de acción (ataque normal, fuerte, crítico, contraataque o Arte).
4. Interacción de tipo y vulnerabilidad.
5. Modificadores temporales pertinentes.
6. Defensa plana del objetivo.
7. Absorción porcentual del objetivo.

### 4.1 Ventaja, desventaja e interacción recíproca

Se conservan los modificadores de interacción ya establecidos:

| Interacción | Multiplicador |
|---|---:|
| Ventaja clara contra la defensa o afinidad del objetivo | **1,50×** |
| Desventaja clara | **0,75×** |
| Interacción recíproca o contrapuesta | **1,25×** |

La interacción recíproca se usa cuando ambos elementos o fuerzas mantienen una relación de oposición mutua definida por el diseño; no se suma además de ventaja o desventaja para el mismo par.

Para evitar combinaciones explosivas, el producto de modificadores situacionales de daño (acción, tipo, estado y bonificaciones temporales) se limita inicialmente a **2,25×**. El escalado de atributos queda fuera de ese límite porque tiene su propio presupuesto del 75 %.

### 4.2 Defensa plana

Se propone una reducción no lineal que conserva utilidad tanto en valores bajos como altos:

\[
M_{defensa}=\frac{100}{100+DEF}
\]

Donde \(DEF\) es la defensa aplicable al canal de daño. Ejemplos:

| Defensa | Daño conservado |
|---:|---:|
| 0 | 100 % |
| 25 | 80 % |
| 50 | 66,67 % |
| 100 | 50 % |
| 150 | 40 % |
| 200 | 33,33 % |
| 300 | 25 % |

Se establece **300** como techo inicial de defensa plana efectiva para el balance ordinario. Valores mayores podrán existir en una fase, escudo o criatura especial, pero deberán ser temporales o contrarrestables; no se usarán para volver irrelevante una configuración completa.

### 4.3 Absorción porcentual

\[
M_{absorción}=1-ABS
\]

La absorción ordinaria total conserva el límite ya establecido de **60 %**. Por tanto, sin escudo, el objetivo siempre recibe al menos el 40 % del daño que haya superado la defensa plana. Los escudos conservan la excepción de diseño y deben tener reglas propias, no una absorción pasiva ilimitada.

La defensa plana y la absorción son capas distintas y no deben sumarse como porcentajes equivalentes.

### 4.4 Daño de varios canales

Si un arma inflige daño físico y elemental en el mismo impacto, se calcula cada canal por separado y luego se suman los resultados:

\[
D_{total}=D_{físico,final}+\sum_kD_{secundario_k,final}
\]

Cada canal usa su defensa, absorción y relación de vulnerabilidad correspondientes. Esto impide que una resistencia elemental reduzca también el componente físico de un arma híbrida.

## 5. Multiplicadores de acción

Valores iniciales para simulación; deberán mantenerse consistentes entre armas y Artes:

| Acción | Multiplicador inicial |
|---|---:|
| Ataque normal | 1,00× |
| Ataque ligero de arma rápida | 0,80–0,95× |
| Ataque fuerte | 1,35–1,70× |
| Ataque cargado completo | 1,80–2,20× |
| Contraataque bien ejecutado | 1,50× |
| Golpe crítico | 1,50× |
| Golpe a punto débil expuesto | 1,25× |

Los multiplicadores de crítico y punto débil pueden combinarse, pero su producto cuenta dentro del límite situacional de 2,25×. Los ataques de Artes tienen multiplicadores propios definidos por coste, duración, riesgo y ventana de ejecución; no deben superar automáticamente a los ataques normales en daño por segundo.

## 6. Velocidad de ataque y perfiles de armas

La velocidad se expresa en ataques efectivos por segundo (APS) para cadenas sostenidas, no como la duración de una animación aislada. Los valores incluyen recuperación entre golpes y deben respetar la lectura visual de cada arma.

| Perfil | Cadencia sostenida objetivo | Daño normal relativo | Identidad |
|---|---:|---:|---|
| Muy rápida | 1,35–1,70 APS | 0,65–0,80× | Presión, acumulación de estados y castigo breve |
| Rápida | 1,05–1,35 APS | 0,80–0,95× | Flexibilidad y ventanas frecuentes |
| Media | 0,75–1,05 APS | 0,95–1,10× | Equilibrio entre daño, alcance y recuperación |
| Pesada | 0,45–0,75 APS | 1,20–1,55× | Gran impacto, ruptura de Postura y compromiso |
| Muy pesada | 0,30–0,50 APS | 1,50–1,90× | Daño alto por apertura, gran riesgo |

Los rangos son objetivos de animación y balance, no una obligación de que todas las armas de una familia compartan idéntica cadencia. La espada larga, estoque, mandoble, espada y escudo, katana y guadaña deben ocupar perfiles diferenciados. La velocidad de ataque derivada de Agilidad y Destreza no podrá superar inicialmente un multiplicador de **1,35×** sobre la cadencia base de cada arma. El límite inferior de velocidad por penalizaciones será **0,70×**. No se permitirá que los atributos conviertan un arma pesada en un arma rápida sin perder su identidad.

## 7. Alcance y rangos de ataque

El alcance se mide desde el origen de ataque del personaje hasta el punto de contacto válido, y debe considerar el volumen del arma, no solo la distancia entre centros.

| Clase de alcance | Distancia efectiva inicial | Uso |
|---|---:|---|
| Corto | 1,2–1,8 m | Combate cercano y castigos rápidos |
| Medio | 1,8–2,8 m | Espadas, lanzas cortas y armas versátiles |
| Largo | 2,8–4,0 m | Mandobles, guadañas y ataques amplios |
| Muy largo | 4,0–6,0 m | Estocadas especiales, armas de asta y Artes |
| Proyectil | Según velocidad y trayectoria | Arco y ataques a distancia |

El alcance real de cada movimiento puede variar. Los ataques amplios deben tener mayor cobertura angular, no necesariamente mayor alcance lineal. Los ataques de muy largo alcance deben tener preparación, recuperación o condiciones de uso que permitan responder al enemigo.

## 8. Escala de Vitalidad de enemigos

La Vitalidad de enemigos se asigna por rol y duración objetivo, no por nivel del jugador de forma automática. La escala siguiente es el punto de partida para una zona avanzada y enemigos que ya deben soportar armas mejoradas.

| Categoría | Vitalidad por barra | Vidas/barras sugeridas | Vitalidad total de referencia |
|---|---:|---:|---:|
| Enemigo común | 1.500–4.000 | 1 | 1.500–4.000 |
| Enemigo resistente | 4.000–8.000 | 1 | 4.000–8.000 |
| Élite | 8.000–15.000 | 1 | 8.000–15.000 |
| Mini-jefe | 12.000–20.000 | 1–2 | 12.000–40.000 |
| Jefe estándar | 15.000–25.000 | 2–3 | 30.000–75.000 |
| Jefe especial | 20.000–35.000 | 3–4 | 60.000–140.000 |
| Jefe final | 25.000–40.000 | 4–5 | 100.000–200.000 |
| Coloso opcional | 30.000–50.000 | 2–4 | 60.000–200.000 |

La tabla expresa rangos de diseño, no valores que deban asignarse indiscriminadamente. Un enemigo común no debe tener decenas de miles de PV solo para acompañar el crecimiento del jugador. Las decenas de miles se reservan principalmente para élites, mini-jefes, jefes y criaturas excepcionales.

Los jefes ya definidos conservan sus reglas de varias barras de Vitalidad, cambios de comportamiento y ejecución entre fases. La pérdida de una barra es permanente durante ese combate. Las transiciones de fase pueden incluir la ventana de vulnerabilidad y posterior invulnerabilidad ya descritas por el diseño.

## 9. Postura de enemigos y duración de combate

La Vitalidad no será el único camino para derrotar enemigos. La Postura debe permitir que el jugador hábil abra ejecuciones incluso frente a objetivos con mucha Vitalidad.

- La Postura es independiente de la Vitalidad.
- Los enemigos recuperan Postura cuando dejan de estar bajo presión.
- La recuperación normal base es 5 % de la Postura máxima por segundo.
- Bajo presión, la recuperación base es 0,5 % por segundo y no recibe bonificaciones de recuperación normal.
- La penalización por Vitalidad baja se aplica según la fórmula consolidada del modelo de estadísticas.
- Cuando la Postura llega a cero, se abre la oportunidad de ejecución según las reglas del tipo de enemigo.
- Los enemigos resistentes a Muertebendita consumen una barra completa de Vitalidad por ejecución y reinician su única barra de Postura.

Rangos de Postura iniciales propuestos por rol:

| Categoría | Postura máxima de referencia |
|---|---:|
| Común | 100–180 |
| Resistente | 180–280 |
| Élite | 250–400 |
| Mini-jefe | 350–550 |
| Jefe | 450–750 |
| Jefe especial/coloso | 600–1.000 |

La Postura no debe crecer en proporción directa a la Vitalidad. Si ambas crecen demasiado, el combate se alarga por duplicado. La resistencia a la ruptura y el ritmo de presión deben diferenciar criaturas, no hacer que todos los jefes sean inmunes a la mecánica central.

Objetivos de duración:
- Enemigo común: 5–15 segundos en enfrentamiento directo.
- Resistente: 15–35 segundos.
- Élite: 25–60 segundos.
- Mini-jefe: 1–3 minutos.
- Jefe: **3–7 minutos**, conforme al objetivo de diseño ya establecido.
- Coloso opcional: 4–8 minutos, con énfasis en movilidad, lectura de patrones y puntos débiles.

La duración se mide para un jugador que utiliza adecuadamente las herramientas de su nivel de progresión. Una estrategia defensiva, una construcción poco eficaz o errores repetidos pueden prolongarla.

## 10. Velocidad y presión ofensiva de enemigos

La velocidad enemiga se define por ventanas de ataque y recuperación, no solo por una estadística global de velocidad.

| Perfil de enemigo | Intervalo típico entre ataques comprometidos | Recuperación tras ataque fallido |
|---|---:|---:|
| Lento/pesado | 2,5–4,5 s | 1,0–2,0 s |
| Metódico | 1,8–3,0 s | 0,7–1,4 s |
| Ágil | 1,0–2,0 s | 0,4–0,9 s |
| Muy ágil | 0,7–1,4 s | 0,25–0,6 s |
| Jefe/fase especial | Patrón variable | Ventanas telegráficas propias |

Un enemigo muy ágil no debe combinar cadencia máxima, daño máximo, gran alcance y recuperación mínima. Cada perfil recibe compensaciones. Los ataques peligrosos deben tener anticipación legible, salvo movimientos expresamente diseñados como reacción o castigo.

## 11. Resistencias, vulnerabilidades y estados

### 11.1 Rangos de resistencia

Las resistencias porcentuales de enemigos se asignan por canal:

| Estado | Resistencia/absorción |
|---|---:|
| Vulnerable | −25 % (recibe 1,25×) |
| Débil | −50 % (recibe 1,50×) |
| Normal | 0 % |
| Resistente | 25 % |
| Muy resistente | 40 % |
| Extremadamente resistente | 60 % |
| Inmune | Solo para excepciones justificadas y comunicadas claramente |

La nomenclatura debe ser consistente: una vulnerabilidad es resistencia negativa; una resistencia reduce el daño. El modificador 1,50× por ventaja y 0,75× por desventaja ya establecido prevalece cuando se aplique el sistema de relaciones de tipo. No se debe sumar de nuevo una vulnerabilidad equivalente por otra etiqueta.

La inmunidad no será una herramienta ordinaria para aumentar la dificultad. Si un jefe tiene inmunidad a un estado, deberá existir una razón de diseño y otras vías eficaces de combate.

### 11.2 Resistencia a estados alterados

Veneno, sangrado y congelamiento utilizan acumulación y resistencia como variables diferentes:
- **Acumulación:** cuánto aporta cada impacto.
- **Umbral:** cuánto debe acumularse para activar el estado.
- **Resistencia:** cuánto se reduce la acumulación recibida.
- **Duración/efecto:** cuánto dura o cuánto daño produce el estado.

Los umbrales de jefes pueden ser mayores que los de enemigos comunes, pero no se recomienda inmunidad universal de jefes a todos los estados. Tras activarse un estado, el umbral puede aumentar temporalmente para evitar aplicaciones repetidas sin contrajuego.

## 12. Modelo de cálculo de daño recibido por enemigos y jugador

El mismo orden de cálculo se aplica a los dos bandos, con parámetros separados:

\[
D_{final}=D_{base}\cdot M_{atributos}\cdot M_{acción}\cdot M_{tipo}\cdot M_{estado}\cdot\frac{100}{100+DEF}\cdot(1-ABS)
\]

Para enemigos, \(M_{atributos}\) se sustituye por sus parámetros ofensivos de criatura. No se fuerza a los enemigos a utilizar los atributos 0–99 del jugador.

Los modificadores defensivos y ofensivos de enemigos deben estar en datos de configuración por criatura/ataque, no codificados como excepciones globales. El balance puede entonces modificar una criatura sin alterar el comportamiento de todas las demás.

## 13. Prueba de coherencia: armas de techo contra enemigos de decenas de miles de PV

Escenario de referencia:
- Arma física de techo: 400 a +10, antes de escalado.
- Escalado máximo inicial: +75 %, por lo que el golpe base previo a modificadores situacionales es 700.
- Cadencia de arma media: 0,9 ataques por segundo.
- Objetivo con 30.000 PV, defensa 100 y absorción física 20 %.
- Sin ventaja, crítico ni Arte.

Daño medio por golpe:

\[
700\cdot\frac{100}{200}\cdot0.80=280
\]

Impactos aproximados para agotar una barra de 30.000 PV:

\[
30.000/280\approx107,1
\]

Tiempo teórico de impactos sostenidos:

\[
107,1/0,9\approx119\text{ segundos}
\]

Esto es daño continuo idealizado, sin contar esquivas, bloqueos, desplazamientos, fases ni ejecuciones. La lucha real se estructura con presión de Postura, ventanas de castigo, cambios de fase y oportunidades de ejecución para alcanzar la duración de jefe prevista de 3–7 minutos. Si el tiempo real supera ampliamente ese rango, primero se revisarán las ventanas de combate, Postura y defensas; no se aumentará automáticamente el daño de todas las armas.

Una ventaja de tipo de 1,50×, antes del límite situacional, elevaría el daño de ese ejemplo a 420 por impacto. La misma ventaja no debe estar disponible permanentemente contra todos los jefes.

## 14. Reglas de escalado por región y progresión

1. El nivel del jugador no debe aumentar automáticamente la Vitalidad de todos los enemigos de manera uniforme.
2. Las zonas tienen bandas de amenaza y una identidad de progresión propia.
3. Un enemigo de una zona inicial sigue siendo peligroso por sus patrones y contexto, pero no debe convertirse en un saco de PV solo porque el jugador haya progresado.
4. Las variantes avanzadas pueden tener más Vitalidad, defensas, patrones o resistencias; no es necesario aumentar todas esas variables simultáneamente.
5. Los jefes conservan parámetros de diseño definidos por encuentro.
6. El sistema de escalado por zona puede ajustar rangos dentro de límites, pero no sustituye el diseño individual de enemigos.

## 15. Límites y reglas de seguridad de balance

- Daño físico de arma a +10 sin escalado: máximo 400.
- Daño de cada canal secundario de arma a +10 sin escalado: máximo 300.
- Bonificación total inicial por escalado de atributos: máximo +75 % del daño base del canal.
- Multiplicador situacional combinado: máximo 2,25×.
- Defensa plana ordinaria efectiva: hasta 300 como rango de balance inicial.
- Absorción ordinaria total: máximo 60 %, salvo excepción de escudos.
- Multiplicador de velocidad por atributos: máximo 1,35× sobre cadencia base.
- Penalización mínima de velocidad: 0,70× sobre cadencia base.
- Resistencias ordinarias máximas: 60 %; inmunidad solo como excepción justificada.
- Jefes: objetivo de duración de 3–7 minutos.
- No usar el escalado automático del jugador para borrar la progresión regional.

Estos límites son topes de balance iniciales, no una garantía de que toda combinación de máximos sea una construcción viable o deseable. Las pruebas deben detectar combinaciones que alcancen demasiados techos simultáneamente.

## 16. Simulaciones obligatorias antes de implementación definitiva

Ejecutar pruebas con:
1. Personaje de inicio y arma sin mejorar.
2. Personaje de nivel medio con arma +5.
3. Personaje avanzado con arma +10.
4. Construcción especializada en daño físico.
5. Construcción especializada en daño elemental.
6. Construcción equilibrada.
7. Enemigo común, resistente, élite, mini-jefe y jefe.
8. Objetivos vulnerables, neutrales, resistentes y muy resistentes.
9. Defensa 0, 100, 200 y 300.
10. Absorción 0 %, 20 %, 40 % y 60 %.
11. Ataques normales, fuertes, críticos, contraataques y Artes.
12. Diferentes cadencias y alcances de armas.
13. Enemigos con varias barras de Vitalidad y reinicio de Postura por ejecución.
14. Combate con errores, desplazamientos y ventanas de invulnerabilidad.

Registrar para cada escenario: daño medio, daño máximo, DPS efectivo, golpes para romper Postura, ejecuciones necesarias, tiempo de combate, daño recibido por el jugador y porcentaje de tiempo en el que el enemigo no permite responder.

## 17. Registro de decisiones

| Elemento | Estado |
|---|---|
| Daño físico máximo de arma +10 sin escalado: 400 | **Decisión expresa del jugador** |
| Daño secundario máximo de arma +10 sin escalado: 300 por canal | **Decisión expresa del jugador** |
| Mejora +0 a +10 lineal, 0,60 a 1,00 | Parámetro inicial propuesto |
| Escalado máximo de atributos +75 % | Parámetro inicial propuesto |
| Multiplicador situacional combinado máximo 2,25× | Parámetro inicial propuesto |
| Defensa plana con fórmula 100/(100+DEF) | Parámetro inicial propuesto |
| Defensa efectiva ordinaria hasta 300 | Parámetro inicial propuesto |
| Absorción ordinaria total máxima 60 % | Regla ya establecida |
| Cadencias, alcances y perfiles de armas | Rangos iniciales propuestos |
| Rangos de Vitalidad de enemigos | Rangos iniciales propuestos |
| Jefes con 3–7 minutos de duración objetivo | Regla de diseño ya establecida |
| Postura separada de Vitalidad y sin barra de stamina | Regla ya establecida |
| Resistencias ordinarias hasta 60 % | Parámetro inicial propuesto |
| Escalado de enemigos por zonas y no por nivel global del jugador | Dirección de diseño establecida |

**Criterio de autoridad:** los máximos de daño de armas de 400 físico y 300 por canal secundario a +10 sin escalado son decisiones expresas. Los restantes parámetros de este documento constituyen una primera especificación de balance asignada para simulación; no deben confundirse con decisiones previamente aprobadas por el jugador. Cualquier ajuste posterior debe actualizar este registro y conservar el historial de cambios.


## 18. Escalado de armas por atributos y clasificación alfabética

### 18.1 Referencia de diseño

El sistema de escalado de armas tomará como referencia conceptual y mecánica los modelos de **Dark Souls** y **Elden Ring**:
- Cada arma posee una o varias afinidades de escalado con atributos.
- La calidad de cada afinidad se expresa mediante letras: **S, A, B, C, D y E**.
- Una letra superior representa una mejor conversión del atributo en daño adicional, pero no una cantidad fija de daño independiente del arma.
- Un arma puede escalar con varios atributos simultáneamente y cada atributo puede tener una letra diferente.
- Las letras son una representación legible de un coeficiente interno; el cálculo real se realiza con valores numéricos.
- El escalado se calcula sobre el daño base del arma y se mantiene separado de la mejora +0 a +10.

No se copiarán tablas internas ni coeficientes exactos de esos juegos. Se adaptará la idea a las ocho estadísticas de Mythical Exodus, a sus curvas y al límite de daño establecido.

### 18.2 Clasificación inicial

La clasificación alfabética se ordena de mayor a menor:

| Rango | Interpretación |
|---|---|
| S | Escalado excepcional |
| A | Escalado excelente |
| B | Escalado muy bueno |
| C | Escalado bueno |
| D | Escalado moderado |
| E | Escalado bajo |
| — | Sin escalado significativo |

Las letras no son porcentajes visibles ni multiplicadores directos. Por ejemplo, no debe interpretarse que S equivale a 100 % adicional o que A equivale a 80 %. Cada rango selecciona una curva/coeficiente de conversión, y el resultado depende también del valor del atributo, la mejora del arma y los límites globales.

### 18.3 Atributos de escalado

Las armas podrán escalar con uno o varios de los ocho atributos del personaje:
- Vitalidad
- Fuerza
- Agilidad
- Resistencia
- Voluntad
- Ruptura
- Destreza
- Armonía

La afinidad de cada arma debe corresponder a su identidad y a las estadísticas de ataque que utiliza. No todas las armas deben escalar con todos los atributos. Las armas físicas se apoyarán en las influencias que determinan el Poder de ataque físico; las armas elementales utilizarán las estadísticas de poder del elemento correspondiente. Las armas híbridas podrán distribuir su escalado entre daño físico y uno o varios canales secundarios.

La matriz de influencias Principal/Secundaria ya establecida para las estadísticas derivadas seguirá siendo la fuente de autoridad para decidir qué atributos pueden contribuir a cada canal. La letra de escalado de un arma determina la intensidad de esa contribución, no modifica la matriz global de atributos.

### 18.4 Modelo matemático propuesto

Para cada canal de daño del arma, el escalado se calcula como suma de contribuciones individuales:

\[
D_{canal}=D_{base,canal}+\sum_{i=1}^{8}C_i(A_i,L_i,U)
\]

Donde:
- \(D_{base,canal}\) es el daño del canal tras la mejora del arma, pero antes del escalado.
- \(A_i\) es el valor actual del atributo correspondiente.
- \(L_i\) es la letra de escalado de ese atributo en esa arma y canal.
- \(U\) es la mejora del arma.
- \(C_i\) es la contribución numérica definida por la curva de atributo y el coeficiente de la letra.

Una formulación equivalente para el diseño de coeficientes es:

\[
C_i=D_{base,canal}\cdot q(L_i)\cdot f_i(A_i)\cdot g_i(U)
\]

La función \(q\) asigna el presupuesto de escalado de la letra; \(f_i\) convierte el atributo en contribución usando sus curvas y rendimientos decrecientes; \(g_i\) determina cómo interactúa la mejora del arma con el escalado. Las funciones definitivas y sus coeficientes numéricos quedan pendientes de simulación y calibración.

### 18.5 Límites y compatibilidad con el techo de daño

El escalado no cambia los límites de daño base establecidos:
- Máximo físico de arma a +10, antes de escalado: **400**.
- Máximo por canal secundario de arma a +10, antes de escalado: **300**.

El daño adicional por escalado se contabiliza aparte. El presupuesto global inicial de escalado de +75 % descrito en la sección 3 se conserva como hipótesis de balance provisional hasta que se simulen las curvas alfabéticas. No se asignará automáticamente el presupuesto completo a cada atributo: cuando un arma escale con varios atributos, sus contribuciones comparten el presupuesto disponible para ese canal.

Una letra S no puede saltarse el límite global de escalado ni convertir por sí sola un arma en una fuente de daño ilimitado. La suma de las contribuciones debe respetar el presupuesto final que se apruebe para el canal.

### 18.6 Variantes y afinidades de arma

El diseño podrá permitir variantes de afinidad que cambien las letras de escalado y la distribución del daño, siguiendo la filosofía de los referentes:
- Una variante puede favorecer un atributo y reducir la afinidad con otros.
- Una variante puede convertir parte del daño físico en un canal elemental, si la identidad del arma lo permite.
- Una variante puede equilibrar varios atributos en lugar de maximizar uno.
- La afinidad no debe modificar el peso, alcance o velocidad inherentes del arma salvo que una modificación concreta lo justifique expresamente.
- No todas las armas tienen que admitir todas las afinidades.

La disponibilidad de afinidades, los materiales, los costes y la reversibilidad de las modificaciones se definirán en el sistema de herrería y progresión de equipo.

### 18.7 Datos necesarios por arma

Cada definición de arma deberá poder expresar, como mínimo:
1. Daño base físico y daño base de cada canal secundario.
2. Nivel de mejora de +0 a +10.
3. Letra de escalado por atributo y por canal de daño.
4. Afinidad o variante aplicada.
5. Velocidad/cadencia base y recuperación de sus movimientos.
6. Alcance, cobertura y perfil de ataques.
7. Daño de Postura por movimiento.
8. Requisitos de atributos, si los tiene.
9. Curvas o coeficientes específicos solo cuando exista una justificación de diseño documentada.

Los datos de escalado deben ser configurables por arma, no codificados mediante excepciones en el motor de combate.

### 18.8 Estado de la decisión

| Elemento | Estado |
|---|---|
| Usar Dark Souls y Elden Ring como referencia para escalado de armas | **Decisión expresa del jugador** |
| Usar rangos alfabéticos S, A, B, C, D y E | **Decisión expresa del jugador** |
| Letras como representación de coeficientes internos, no porcentajes literales | Regla de implementación recomendada |
| Escalado múltiple con varios atributos | Modelo de referencia adoptado |
| Adaptar las letras a los ocho atributos de Mythical Exodus | Requisito del sistema |
| Coeficientes numéricos definitivos de S–E | Pendientes de simulación |
| Interacción exacta entre mejora +0–+10 y escalado | Pendiente de calibración |
| Afinidades y variantes disponibles por arma | Pendiente de diseño de herrería |
| Presupuesto global de escalado de +75 % | Hipótesis provisional que debe validarse contra el modelo alfabético |

**Criterio de autoridad:** la clasificación por letras y el uso de los modelos de Dark Souls/Elden Ring como referencia quedan establecidos. Los coeficientes numéricos no se fijan por intuición ni se equiparan directamente a porcentajes de esos juegos: deben derivarse mediante simulaciones con armas rápidas, medias y pesadas, armas híbridas y construcciones especializadas.


## 19. Calibración del escalado alfabético y límite de daño por golpe normal

### 19.1 Límite normativo de daño

**Ningún golpe normal del jugador podrá infligir más de 2.500 puntos de daño total por impacto.** Este límite es un techo absoluto del daño final de un golpe normal, no un objetivo de daño ni un valor que todas las armas deban alcanzar.

Se entiende por golpe normal cualquier impacto producido por los movimientos ordinarios del arma: ataques ligeros, ataques fuertes, golpes de cadena y ataques cargados que formen parte del repertorio estándar del arma. El límite también se aplica si ese impacto recibe una bonificación crítica, de punto débil, ventaja elemental o cualquier otro modificador.

El límite se aplica al daño total combinado de todos los canales que impactan en el mismo golpe, después del escalado, modificadores, defensa y absorción. No se aplica por separado a cada canal.

Las Artes de combate, ejecuciones Muertebendita y efectos de daño que sean explícitamente habilidades especiales no se clasifican como golpes normales. Tendrán presupuestos propios y deberán balancearse por coste, preparación, riesgo, disponibilidad y daño total. No podrán convertirse en una vía para repetir sin coste el daño de un golpe normal.

Regla de cálculo:

\[
D_{normal,total}=\min\left(2500,\sum_{k=1}^{n}D_{final,k}\right)
\]

El límite se aplica una sola vez al resultado agregado del impacto, no a cada componente individual. La interfaz de combate debe mostrar el daño realmente aplicado después del límite.

### 19.2 Coeficientes iniciales de las letras

Se fija la siguiente calibración de partida. Los porcentajes indican la contribución máxima de un atributo con valor 99, respecto al daño base del canal a la mejora actual, antes de aplicar el límite compartido de escalado:

| Letra | Coeficiente máximo del atributo a 99 |
|---|---:|
| S | +55 % |
| A | +40 % |
| B | +27,5 % |
| C | +17,5 % |
| D | +10 % |
| E | +5 % |
| — | +0 % |

Estos porcentajes son coeficientes propios de Mythical Exodus, no equivalencias copiadas de Dark Souls o Elden Ring. Mantienen diferencias perceptibles entre rangos sin convertir una sola letra S en una duplicación automática del daño.

Cuando un arma escala con varios atributos, se suman sus contribuciones y se aplica un techo compartido:

\[
B_{arma,canal}=\min\left(0.75,\sum_i q(L_i)\cdot f(A_i)\right)
\]

\[
D_{escalado,canal}=D_{base,canal}\cdot(1+B_{arma,canal})
\]

Donde \(q(L_i)\) es el coeficiente de la tabla y \(f(A_i)\) es la curva normalizada del atributo, entre 0 y 1. El límite compartido de +75 % conserva el presupuesto provisional anterior y evita que un arma con cuatro o cinco atributos de escalado acumule todas las bonificaciones máximas sin control.

Ejemplos a atributo 99, antes de otros modificadores:
- Una afinidad S aporta hasta +55 %.
- Una afinidad A aporta hasta +40 %.
- S + B suma +82,5 %, pero queda limitada a +75 %.
- B + C + D suma +55 %.
- S + A queda limitada a +75 %.

### 19.3 Curva de atributo

La letra define la intensidad máxima; el atributo determina cuánto de esa intensidad se obtiene. Para la primera calibración se utiliza una curva normalizada por tramos, con crecimiento más eficiente en la primera mitad y rendimientos decrecientes en los tramos altos:

| Valor del atributo | Factor de curva \(f(A)\) |
|---:|---:|
| 0 | 0,00 |
| 10 | 0,12 |
| 20 | 0,25 |
| 30 | 0,40 |
| 40 | 0,52 |
| 50 | 0,63 |
| 60 | 0,73 |
| 70 | 0,82 |
| 80 | 0,90 |
| 90 | 0,96 |
| 99 | 1,00 |

Entre los puntos de la tabla se interpola linealmente. La curva se aplica al atributo individual y no sustituye la fórmula de crecimiento de estadísticas derivadas. En la integración definitiva, se deberá comprobar que la progresión del escalado se corresponde con los tramos y rendimientos decrecientes aprobados para los atributos.

### 19.4 Interacción con la mejora del arma

El escalado se calcula sobre el daño base que tenga el canal en el nivel de mejora actual. Por tanto, mejorar el arma incrementa tanto su daño base como el valor absoluto que puede aportar el escalado, sin cambiar la letra de afinidad.

\[
D_{predefensa,canal}=D_{base,+10,canal}\cdot U(n)\cdot(1+B_{arma,canal})
\]

La fórmula se aplica por separado a cada canal. La mejora no concede una segunda bonificación porcentual independiente al escalado: solo aumenta la base sobre la que se calcula.

### 19.5 Comprobaciones de techo

Los casos de prueba extremos deben incluir:
- Arma física de 400 a +10, escalado S y atributo 99.
- Arma física de 400 a +10, escalado múltiple S+A y atributos 99.
- Arma híbrida con físico 400 y varios canales secundarios de 300.
- Afinidad elemental con S en el atributo correspondiente.
- Impactos con ventaja, punto débil y crítico simultáneos.
- Objetivos con defensa y absorción cero, para comprobar el techo absoluto sin mitigación.

Un arma física de 400 con escalado S alcanza 620 de daño previo a modificadores situacionales. Con el máximo situacional de 2,25× alcanzaría 1.395 antes de defensas, por debajo del límite de 2.500. Las configuraciones híbridas con varios canales pueden producir una suma superior; en esos casos se aplica el límite agregado de 2.500 al impacto normal.

### 19.6 Reglas de implementación

1. Calcular cada canal de daño por separado.
2. Aplicar la letra y la curva de cada atributo relevante.
3. Aplicar el presupuesto compartido de escalado máximo de +75 % por canal.
4. Aplicar modificadores de acción y tipo, respetando el límite situacional de 2,25×.
5. Aplicar defensa y absorción de cada canal.
6. Sumar el daño final de todos los canales del impacto.
7. Si el movimiento es un golpe normal, limitar el resultado total a 2.500.
8. Registrar por separado el daño calculado antes del límite y el daño efectivamente aplicado, para telemetría y balance.

El límite debe implementarse en la capa de resolución final del impacto, no en la interfaz ni únicamente en los datos de las armas. Así no puede eludirse mediante una afinidad, un efecto temporal o un canal secundario adicional.

### 19.7 Registro de autoridad actualizado

| Elemento | Estado |
|---|---|
| Ningún golpe normal supera 2.500 de daño total por impacto | **Decisión expresa del jugador** |
| Aplicar el límite al total combinado de canales | Regla técnica para cumplir la decisión |
| Coeficientes S 55 %, A 40 %, B 27,5 %, C 17,5 %, D 10 %, E 5 % | **Calibración asignada al diseñador** |
| Presupuesto compartido de escalado máximo +75 % por canal | Calibración de balance |
| Curva normalizada de atributo 0–99 | Calibración inicial para simulación |
| Artes y ejecuciones fuera de la categoría de golpe normal | Clasificación técnica; requieren presupuestos propios |
| Aplicar el límite después de defensas y suma de canales | Regla de implementación obligatoria |

**Criterio de autoridad:** el techo de 2.500 por golpe normal es normativo. Los coeficientes y la curva anteriores constituyen la calibración inicial asignada; podrán afinarse mediante pruebas, pero cualquier ajuste deberá preservar el techo absoluto de 2.500 y la jerarquía S>A>B>C>D>E.


## 20. Resultado de la simulación y baseline de balance

La batería inicial de pruebas y sus supuestos están documentados en [combat-balance-simulation.md](combat-balance-simulation.md).

Se recomienda adoptar como baseline de simulación:
- Coeficientes alfabéticos: S +55 %, A +40 %, B +27,5 %, C +17,5 %, D +10 %, E +5 %.
- Curva de atributo 0–99 documentada en la sección 19.3.
- Presupuesto compartido máximo de +75 % por canal.
- Perfiles de referencia: rápida 220 físico/1,50 APS; media 300 físico/0,90 APS; pesada 400 físico/0,55 APS; híbrida 200 físico + 100 fuego/0,95 APS, todos los daños base indicados a +10 antes del escalado.
- Jefe estándar de prueba: 3 barras de 20.000 PV, 550 de Postura, defensa 100, absorción 20 % y disponibilidad efectiva de ataque del jugador del 45 %.
- Mantener el límite de 2.500 de daño total por golpe normal después de sumar todos los canales y aplicar las mitigaciones.

Resultados de referencia:
- Comunes: 11–13 s.
- Resistentes: 22–25 s.
- Élites: 39–46 s.
- Mini-jefes: 74–89 s.
- Jefe de tres barras: 5:44–6:55.

La configuración híbrida inicial de 250 físico + 150 fuego produjo un DPS activo demasiado alto respecto a los demás perfiles. La prueba ajustada de 200 físico + 100 fuego alcanza aproximadamente 150 DPS activo contra el jefe de referencia, frente a 136–164 de los demás arquetipos. Se adopta como perfil híbrido de referencia, no como estadística obligatoria de todas las armas híbridas.

La prueba muestra que las armas pesadas compensan su menor DPS sostenido con mayor daño de Postura por impacto; las rápidas mantienen presión por cadencia; las híbridas conservan versatilidad sin dominar el daño por segundo.

**Alcance de validación:** se ha simulado daño saliente, defensa enemiga, Postura, ejecuciones y duración aproximada. La supervivencia del jugador y los estados alterados siguen pendientes porque la Vitalidad máxima definitiva, el catálogo de daño enemigo y los parámetros completos de acumulación de estados aún no están cerrados. No se deben presentar como validados hasta completar esas pruebas.
