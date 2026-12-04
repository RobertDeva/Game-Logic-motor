# Escala de combate, daño de armas y diseño de enemigos

**Proyecto:** Mythical Exodus  
**Estado:** especificación de balance revisada tras la decisión de que los 300 puntos secundarios son un presupuesto conjunto por arma. Se alinea el cálculo de defensa con el modelo v1.0 implementado y se registra la auditoría de brechas de implementación. Los límites elegidos por el jugador son normativos; los demás valores siguen siendo parámetros de calibración.  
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

| Presupuesto de daño del arma | Máximo a +10, antes de escalado |
|---|---:|
| Daño físico | **400** |
| Suma de todos los canales secundarios | **300** |
| **Presupuesto base total máximo** | **700** |

El máximo físico de 400 corresponde al arma de mayor daño físico del catálogo cuando alcanza la mejora +10. No significa que todas las armas físicas deban alcanzar 400.

Los **300 puntos secundarios son un presupuesto compartido por el arma completa**, no un máximo por elemento. Si un arma tiene fuego, hielo y electricidad, la suma de esos tres canales no puede superar 300 a +10 antes del escalado. El arma puede distribuirlos libremente entre uno o varios canales, siempre que la suma respete el límite.

Ejemplos válidos de distribución secundaria:
- 300 fuego.
- 150 fuego + 150 hielo.
- 100 fuego + 100 hielo + 100 electricidad.
- 75 fuego + 75 hielo + 75 electricidad + 75 oscuridad.
- Cualquier otra distribución no negativa cuya suma sea como máximo 300.

La cantidad de canales no multiplica el presupuesto. Añadir un elemento divide o redistribuye los 300 puntos disponibles; no crea daño base adicional.

Estos límites son daño base del arma, no daño final por impacto. El escalado, Voluntad y los modificadores de combate pueden aumentar el resultado, sujeto al límite de 2.500 de daño total por golpe normal.


### 2.2 Progresión de mejora +0 a +10

Se adopta una progresión lineal de referencia para el multiplicador de mejora:

\[
U(n)=0.60+0.04n,\qquad 0\le n\le10
\]

\[
D_{arma,n}=D_{arma,+10}\cdot U(n)
\]

| Mejora | Multiplicador | Daño físico máximo | Presupuesto secundario combinado máximo |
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

El presupuesto secundario de la tabla es la suma de todos los canales secundarios del arma en ese nivel de mejora. No debe interpretarse como el máximo permitido para cada canal individual.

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

La bonificación de atributos se calcula antes de los multiplicadores situacionales. El presupuesto se comparte entre los atributos que influyen en cada componente; no se concede el 75 % completo por cada atributo. Además, Voluntad aplica una bonificación universal independiente de hasta +15 % a cada componente de daño de Vitalidad, conforme al modelo matemático y al cálculo ofensivo v1.0. No se vuelve a incluir Voluntad dentro de los coeficientes directos del componente.


## 4. Fórmula completa de daño

La potencia ofensiva se calcula por componente. Para el modelo v1.0, la potencia previa a defensa es:

\[
P_k=D_{base,k}\cdot U(n)\cdot(1+B_k)\cdot M_{acción,k}\cdot M_{condición,k}\cdot M_{Voluntad}
\]

\[
M_{Voluntad}=1+0.15\cdot f(Voluntad)
\]

Donde (B_k) es la suma de coeficientes de escalado declarados para ese componente, multiplicados por las curvas de sus atributos, y no puede superar 0,75. Voluntad se aplica una sola vez y no aumenta automáticamente la Postura.

Después, cada componente se resuelve contra la defensa y resistencia de su tipo:

\[
D_{plano,k}=\max(0,P_k-DEF_k)
\]

\[
R_k=clamp(R_{estadística,k}+R_{equipo,k}+R_{estado,k},R_{min,k},R_{max,k})
\]

\[
D_{final,k}=D_{plano,k}\cdot(1-R_k)\cdot M_{vulnerabilidad,k}
\]

Finalmente se suman todos los componentes del mismo impacto. Si el impacto es un golpe normal, el límite de 2.500 se aplica una sola vez al total agregado, después de todas las defensas y modificadores.

### 4.1 Ventaja, desventaja e interacción recíproca

Se conservan los modificadores de interacción ya establecidos:

| Interacción | Multiplicador |
|---|---:|
| Ventaja clara contra la defensa o afinidad del objetivo | **1,50×** |
| Desventaja clara | **0,75×** |
| Interacción recíproca o contrapuesta | **1,25×** |

La interacción recíproca se usa cuando ambos elementos o fuerzas mantienen una relación de oposición mutua definida por el diseño; no se suma además de ventaja o desventaja para el mismo par.

Para evitar combinaciones explosivas, el producto de modificadores situacionales de daño (acción, tipo, estado y bonificaciones temporales) se limita inicialmente a **2,25×**. El escalado de atributos y la bonificación universal de Voluntad quedan fuera de ese límite porque tienen presupuestos propios.

### 4.2 Defensa plana

El modelo matemático v1.0 y el código actual utilizan defensa plana por componente:

\[
D_{plano,k}=\max(0,P_k-DEF_k)
\]

La defensa plana se resta de la potencia de cada canal antes de aplicar la resistencia porcentual. No es un multiplicador porcentual universal. Ejemplo para un componente con 100 puntos de potencia:

| Defensa plana | Potencia restante |
|---:|---:|
| 0 | 100 |
| 25 | 75 |
| 50 | 50 |
| 75 | 25 |
| 100 | 0 |

Se conserva **300** como techo inicial de defensa plana ordinaria efectiva, sujeto a calibración por tipo de daño. Los valores de defensa deben ajustarse en relación con la escala de potencia de los componentes. Una defensa de 100 puede reducir mucho o anular un componente secundario pequeño, aunque apenas afecte a uno físico grande.

**Advertencia de balance multicanal:** la defensa plana se aplica a cada componente de manera independiente. Por eso, dividir los 300 puntos secundarios entre muchos canales puede reducir el daño agregado contra un objetivo con defensa plana alta en todos esos tipos. Esto es una consecuencia del modelo implementado, no un aumento de presupuesto. Los perfiles defensivos deben ser específicos por tipo y no asignar automáticamente la misma defensa elevada a todos los elementos.

### 4.3 Resistencia porcentual y absorción

La resistencia porcentual combina las fuentes defensivas configuradas:

\[
R_k=clamp(R_{estadística,k}+R_{equipo,k}+R_{estado,k},R_{min,k},R_{max,k})
\]

\[
D_{final,k}=D_{plano,k}\cdot(1-R_k)\cdot M_{vulnerabilidad,k}
\]

La contribución derivada de estadísticas tiene un máximo inicial de **20 % por tipo**. La resistencia/absorción ordinaria total no puede superar **60 %**, salvo reglas especiales de escudo expresamente definidas. El perfil de contenido debe respetar ese máximo; que el constructor técnico permita configurar otros límites no convierte esos valores en balance aprobado.

Defensa plana y resistencia porcentual son capas distintas. La vulnerabilidad se aplica una sola vez y no debe duplicar una ventaja elemental ya contabilizada.

### 4.4 Daño de varios canales

Si un arma inflige daño físico y uno o más daños secundarios en el mismo impacto, se calcula cada componente por separado y luego se suman los resultados:

\[
D_{total}=D_{físico,final}+\sum_kD_{secundario_k,final}
\]

La suma de los valores base de todos los canales secundarios de un arma a +10 debe cumplir:

\[
\sum_kD_{secundario_k,base}\le300
\]

Cada canal utiliza su propia letra, atributos de escalado, defensa plana, resistencia y vulnerabilidad. Una resistencia elemental no reduce el componente físico. La distribución entre canales no aumenta el presupuesto base total: el arma conserva como máximo 400 físico + 300 secundarios combinados.

El límite de 2.500 se aplica una sola vez al daño agregado final del golpe normal, nunca por canal.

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

Los multiplicadores de crítico y punto débil pueden combinarse, pero su producto cuenta dentro del límite situacional de 2,25× para ataques normales. Las Artes de combate no están sujetas al techo de 2.500 ni al límite situacional de golpes normales: usan presupuestos propios definidos por coste, duración, riesgo, preparación y ventana de ejecución.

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

- La Postura es una magnitud distinta de la Vitalidad, con capacidad, mitigación y recuperación propias; sin embargo, un impacto directo que causa daño efectivo a Vitalidad también aplica presión de Postura, salvo excepción explícita de la acción.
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

El mismo orden de cálculo se aplica a ambos bandos, con parámetros separados. Para cada componente:

\[
P_k=D_{base,k}\cdot M_{atributos,k}\cdot M_{acción,k}\cdot M_{estado,k}\cdot M_{Voluntad}
\]

\[
D_{final,k}=\max(0,P_k-DEF_k)\cdot(1-R_k)\cdot M_{vulnerabilidad,k}
\]

Para enemigos, (M_{atributos}) se sustituye por sus parámetros ofensivos de criatura. No se fuerza a los enemigos a utilizar los atributos 0–99 del jugador. La suma de componentes se limita a 2.500 únicamente cuando el impacto pertenece a la categoría de golpe normal del jugador; las demás categorías requieren presupuestos propios.

Los perfiles defensivos y ofensivos de enemigos deben estar en datos de configuración por criatura/ataque, no codificados como excepciones globales. Cada tipo de daño puede tener defensa y resistencia distintas.


## 13. Prueba de coherencia: armas de techo contra enemigos de decenas de miles de PV

Escenario de referencia:
- Arma física de 400 a +10.
- Escalado S al máximo: +55 %.
- Voluntad 99: multiplicador universal de 1,15×.
- Defensa plana del objetivo: 100.
- Resistencia/absorción del objetivo: 20 %.
- Sin ventaja, crítico ni Arte.
- Cadencia de referencia: 0,90 APS.

Potencia antes de defensa:

\[
400\cdot1.55\cdot1.15=713
\]

Daño final por impacto:

\[
(713-100)\cdot0.80=490.4
\]

Impactos teóricos para agotar una barra de 30.000 PV:

\[
30.000/490.4\approx61.17
\]

Tiempo idealizado de impactos conectados:

\[
61.17/0.90\approx68.0\text{ segundos}
\]

Este resultado es daño continuo idealizado, sin contar esquivas, bloqueos, desplazamientos, fases ni ejecuciones. La duración real depende de ventanas de ataque y Postura. En la prueba de jefe de tres barras, la ruptura de Postura ocurre antes de agotar la barra por daño directo para los cuatro arquetipos de referencia, por lo que el tiempo final sigue dominado por la cadencia, la disponibilidad de ataque y la resistencia postural.

Una ventaja de tipo de 1,50× se aplica al componente correspondiente y cuenta dentro del límite situacional de 2,25×. La ventaja no debe estar disponible permanentemente contra todos los jefes.

## 14. Reglas de escalado por región y progresión

1. El nivel del jugador no debe aumentar automáticamente la Vitalidad de todos los enemigos de manera uniforme.
2. Las zonas tienen bandas de amenaza y una identidad de progresión propia.
3. Un enemigo de una zona inicial sigue siendo peligroso por sus patrones y contexto, pero no debe convertirse en un saco de PV solo porque el jugador haya progresado.
4. Las variantes avanzadas pueden tener más Vitalidad, defensas, patrones o resistencias; no es necesario aumentar todas esas variables simultáneamente.
5. Los jefes conservan parámetros de diseño definidos por encuentro.
6. El sistema de escalado por zona puede ajustar rangos dentro de límites, pero no sustituye el diseño individual de enemigos.


## 15. Límites y reglas de seguridad de balance

- Daño físico de arma a +10 sin escalado: máximo **400**.
- Suma de todos los daños secundarios de un arma a +10 sin escalado: máximo **300**.
- Presupuesto base total máximo del arma: **700**.
- Bonificación directa de atributos por componente: máximo **+75 %**.
- Bonificación universal de Voluntad: máximo **+15 %**.
- Multiplicador situacional combinado: máximo **2,25×**.
- Defensa plana ordinaria efectiva: hasta 300 como rango inicial; debe calibrarse por tipo.
- Resistencia/absorción ordinaria total: máximo **60 %**, salvo excepción de escudos.
- Contribución de resistencia derivada de estadísticas: máximo inicial **20 % por tipo**.
- Multiplicador de velocidad por atributos: máximo 1,35× sobre cadencia base.
- Penalización mínima de velocidad: 0,70× sobre cadencia base.
- Jefes: objetivo de duración de 3–7 minutos.
- Ningún golpe normal puede superar **2.500 de daño total agregado por impacto**, después de defensas y mitigaciones.
- No usar el escalado automático del jugador para borrar la progresión regional.

Estos límites son topes de balance, no una garantía de que toda combinación de máximos sea una construcción viable o deseable. Las pruebas deben detectar combinaciones que alcancen demasiados techos simultáneamente.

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
| Daño secundario máximo combinado de arma +10 sin escalado: 300 | **Decisión expresa del jugador** |
| Mejora +0 a +10 lineal, 0,60 a 1,00 | Parámetro inicial propuesto |
| Escalado máximo de atributos +75 % | Parámetro inicial propuesto |
| Multiplicador situacional combinado máximo 2,25× | Parámetro inicial propuesto |
| Defensa plana restada por componente antes de la resistencia porcentual | Modelo matemático y código v1.0 |
| Defensa efectiva ordinaria hasta 300 | Parámetro inicial propuesto |
| Absorción ordinaria total máxima 60 % | Regla ya establecida |
| Cadencias, alcances y perfiles de armas | Rangos iniciales propuestos |
| Rangos de Vitalidad de enemigos | Rangos iniciales propuestos |
| Jefes con 3–7 minutos de duración objetivo | Regla de diseño ya establecida |
| Postura separada de Vitalidad y sin barra de stamina | Regla ya establecida |
| Resistencias ordinarias hasta 60 % | Parámetro inicial propuesto |
| Escalado de enemigos por zonas y no por nivel global del jugador | Dirección de diseño establecida |

**Criterio de autoridad:** los máximos de daño de armas de 400 físico y 300 secundarios combinados a +10 sin escalado son decisiones expresas. Los restantes parámetros de este documento constituyen una primera especificación de balance asignada para simulación; no deben confundirse con decisiones previamente aprobadas por el jugador. Cualquier ajuste posterior debe actualizar este registro y conservar el historial de cambios.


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
- Presupuesto conjunto de todos los canales secundarios de arma a +10, antes de escalado: **300**.

El daño adicional por escalado se contabiliza aparte. El presupuesto de +75 % se aplica por componente de daño, mientras que el límite de 300 se comparte entre todos los canales secundarios del arma. No se asignará automáticamente el presupuesto completo a cada atributo: cuando un arma escale con varios atributos, sus contribuciones comparten el presupuesto disponible para ese canal.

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
1. Daño base físico y distribución del presupuesto secundario compartido entre todos los canales.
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
- Arma con 400 físico y un presupuesto secundario total de 300 distribuido entre uno y siete canales.
- Afinidad elemental con S en el atributo correspondiente.
- Impactos con ventaja, punto débil y crítico simultáneos.
- Objetivos con defensa y absorción cero, para comprobar el techo absoluto sin mitigación.

Un arma física de 400 con escalado S y Voluntad 99 alcanza 713 de potencia antes de modificadores situacionales. Con el máximo situacional de 2,25× alcanza 1.604,25 antes de defensas. Un arma con 400 físico y 300 secundarios combinados, si todos sus componentes alcanzan el máximo de escalado de +75 % y Voluntad 99, puede llegar a 3.169,69 antes de defensas y activa el límite agregado de 2.500 en un objetivo sin mitigación.

### 19.6 Reglas de implementación

1. Calcular cada componente y su potencia base, aplicando la mejora del arma una sola vez.
2. Aplicar la letra y la curva de cada atributo relevante; limitar la suma de coeficientes directos de cada componente a +75 %.
3. Aplicar Voluntad una sola vez como multiplicador universal de hasta +15 %.
4. Aplicar los modificadores de acción, tipo y estado, respetando el límite situacional combinado de 2,25×.
5. Aplicar la defensa plana, la resistencia porcentual y la vulnerabilidad propias de cada tipo.
6. Sumar el daño final de todos los componentes del mismo impacto.
7. Si el movimiento es un golpe normal, limitar una sola vez el total a 2.500.
8. Registrar daño predefensa, daño postmitigación, daño recortado por el límite y daño realmente aplicado.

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

La batería revisada está documentada en [combat-balance-simulation.md](combat-balance-simulation.md). La simulación anterior queda sustituida porque usaba una defensa multiplicativa distinta de la fórmula v1.0 implementada, omitía el multiplicador de Voluntad y no probaba el presupuesto secundario combinado.

Baseline revisado:
- Coeficientes: S +55 %, A +40 %, B +27,5 %, C +17,5 %, D +10 %, E +5 %.
- Curvas v1.0 del código para los atributos y Voluntad.
- Presupuesto de escalado directo máximo: +75 % por componente.
- Voluntad: hasta +15 % universal.
- Daño base máximo a +10: 400 físico + 300 secundarios combinados.
- Arquetipos: rápida 220 físico/1,50 APS; media 300 físico/0,90 APS; pesada 400 físico/0,55 APS; híbrida 200 físico + 150 fuego/0,95 APS.
- Jefe estándar: 3 barras de 20.000 PV, 550 de Postura, defensa plana 100, resistencia 20 % y disponibilidad efectiva de ataque del jugador del 45 %.
- Límite de 2.500 de daño total por golpe normal, después de sumar todos los canales y aplicar mitigaciones.

Resultados revisados:
- Comunes: 8,6–10,5 s.
- Resistentes: 22,1–25,1 s.
- Élites: 39,5–45,6 s.
- Mini-jefes: 73,7–88,9 s.
- Jefe de tres barras: 5:44–6:55.

La batería ampliada confirma que distribuir el mismo presupuesto secundario entre más canales no aumenta el daño total base. Sin embargo, con defensa plana independiente por tipo, muchos canales pequeños pueden perder más daño que uno o dos canales grandes. Esto exige perfiles defensivos específicos y pruebas con resistencias desiguales; no se debe asumir que más elementos hacen automáticamente mejor o peor un arma.

**Alcance de validación:** se ha recalculado daño saliente, mitigación enemiga, presión de Postura y tiempos deterministas. La supervivencia completa aún requiere pruebas con Vitalidad definitiva y patrones reales. Los presupuestos de Artes, Muertebendita y estados alterados quedan definidos como baseline en las secciones 22 y 23, pendientes de playtest.


## 21. Auditoría de implementación: brechas que deben cerrarse

La revisión de los componentes actuales del dominio detecta estas diferencias entre la especificación y el código:

1. **Componentes múltiples:** `OffensiveDamageCalculator` y `DefensiveDamageCalculator` ya aceptan y calculan varios componentes de daño de forma independiente. Se rechazan claves duplicadas y se conserva el resultado por componente.
2. **Escalado:** el cálculo ofensivo v1.0 limita la suma de coeficientes directos a 0,75 y aplica Voluntad como multiplicador universal de hasta 1,15×.
3. **Presupuesto de arma pendiente:** `OffensiveDamageComponentDefinition` valida que la potencia base no sea negativa, pero no conoce la categoría física/secundaria ni valida 400 físico y 300 secundarios combinados. Esa validación debe pertenecer a la definición/validador de contenido del arma.
4. **Defensa alineada:** `DefensiveDamageCalculator` resta defensa plana por componente, aplica resistencia porcentual y después vulnerabilidad. La fórmula multiplicativa anterior (100/(100+DEF)) no representa el código v1.0 y queda retirada como fórmula de esta especificación.
5. **Tope de resistencia pendiente:** el constructor de perfiles permite que el máximo total configurado llegue hasta 100 %. La política de contenido ordinario debe restringirlo a 60 %, salvo escudos u otra excepción aprobada.
6. **Tope de 2.500 pendiente:** no está implementado en `OffensiveDamageCalculator`, `DefensiveDamageCalculator` ni `CombatResourceImpactApplier`. Este último recibe daño ya resuelto y no sabe si procede de un golpe normal, un Arte o un estado. El límite debe aplicarse en una capa de resolución final del impacto, después de sumar componentes postmitigación y antes de construir `CombatResourceImpact`.
7. **Mejora del arma:** el multiplicador +0 a +10 no aparece en `OffensiveDamageCalculator`; la potencia base que recibe debe llegar ya ajustada por la mejora, sin aplicarla dos veces.

Estas brechas no invalidan la capacidad arquitectónica de representar armas multicanal, pero sí impiden afirmar que las restricciones normativas estén garantizadas por el código. Deben convertirse en validaciones y pruebas automatizadas antes de considerar cerrada la implementación.


## 22. Presupuesto de daño ofensivo de los enemigos

### 22.1 Separación entre jugador y enemigos

Los enemigos no utilizan el sistema de mejora de armas del jugador:
- No reciben multiplicadores de arma +0 a +10.
- No usan el presupuesto de 400 de daño físico y 300 de daño secundario de las armas del jugador.
- No reciben automáticamente el escalado de atributos de arma de hasta +75 % ni el multiplicador universal de Voluntad del jugador.
- Sus ataques se definen mediante perfiles propios de criatura: fuerza anatómica, masa, arma fija si la poseen, técnica, velocidad, fase y categoría.
- Un arma portada por un enemigo es parte de su perfil de criatura y no progresa por refuerzos. Su calidad y daño son estáticos salvo una transformación narrativa o mecánica explícita.

La dificultad se distribuye entre daño moderado, frecuencia, alcance, presión de Postura, número de atacantes, patrones, estados y ventanas de respuesta. No se iguala automáticamente el poder ofensivo del jugador avanzado.

### 22.2 Daño esperado por impacto enemigo

Los porcentajes expresan el daño final que recibe el jugador después de sus defensas y resistencias, como proporción de su Vitalidad máxima actual.

| Categoría/ataque | Daño final esperado por impacto |
|---|---:|
| Común, ataque ordinario | 3–5 % |
| Resistente, ataque ordinario | 4–6 % |
| Élite, ataque ordinario | 5–7 % |
| Mini-jefe, ataque ordinario | 6–9 % |
| Jefe, ataque ordinario | 5–8 % |
| Jefe, ataque fuerte claramente telegrafiado | 9–13 % |
| Jefe, ataque excepcional de alto riesgo | 14–18 % |

Los ataques rápidos de una cadena deben situarse en el extremo inferior. Los golpes lentos, difíciles de esquivar o con gran recuperación pueden acercarse al extremo superior. Las cadenas se calibran por daño total de secuencia, no solo por golpe individual. Un ataque excepcional no debe combinar daño máximo con seguimiento perfecto, gran área, velocidad alta y recuperación corta.

El porcentaje es un objetivo postmitigación, no una instrucción para ignorar defensas. El daño bruto del movimiento se resuelve contra defensa plana, resistencia y vulnerabilidad del jugador hasta alcanzar el rango previsto. Los ataques excepcionales deben anunciarse y ofrecer una respuesta legible.

### 22.3 Escalado de enemigos sin refuerzo de armas

El escalado por zona puede modificar el daño intrínseco dentro de límites específicos del arquetipo. No simula refuerzos de arma ni copia la progresión ofensiva del jugador. Vitalidad, daño, Postura y defensa se calibran por separado.

El límite de 2.500 no se aplica a los enemigos: es una regla del jugador para sus golpes normales. El daño enemigo permanece sujeto a los presupuestos porcentuales y a las reglas de encuentro de esta sección.

## 23. Estados alterados: acumulación, duración y daño

### 23.1 Reglas comunes de acumulación

Cada estado mantiene un medidor independiente por objetivo. La acumulación recibida es:

\[
A_{recibida}=A_{base}\cdot(1-R_{estado})
\]

- Umbral base de activación: **100 unidades**.
- Si el objetivo no recibe acumulación durante **2 segundos**, el medidor decae a **8 unidades por segundo**.
- Al activarse, el medidor se consume.
- Tras cada activación, el siguiente umbral aumenta temporalmente un **50 %** durante 15 segundos. Si no vuelve a activarse durante ese periodo, retorna gradualmente al valor base.
- Los estados del mismo tipo no se acumulan en paralelo.
- La acumulación de un mismo estado por impacto se suma antes de comprobar el umbral; dividir un impacto en componentes no duplica acumulación.
- Los jefes tienen umbrales y reducciones de control superiores, pero no son inmunes por defecto.

### 23.2 Acumulación de referencia por impacto

| Perfil del impacto | Acumulación base |
|---|---:|
| Muy rápido/ligero | 7–9 |
| Rápido | 9–11 |
| Medio | 11–14 |
| Pesado | 15–19 |
| Arte de combate | Presupuesto propio, normalmente 1,25–2,0 veces un impacto pesado según coste |

La cadencia no debe convertir armas rápidas en la mejor opción universal para todos los estados. Se comparan acumulación por segundo, exposición, alcance, riesgo y coste.

### 23.3 Veneno

- Umbral base: **100**.
- Duración: **10 segundos**.
- Daño: **0,5 % de la Vitalidad máxima del objetivo por segundo**, en 10 pulsos.
- Daño acumulado máximo por activación: **5 % de la Vitalidad máxima**.
- En jefes y colosos: máximo **2 % de la Vitalidad de la barra actual** por activación, distribuido durante los mismos 10 segundos.
- Una nueva activación no crea una instancia paralela ni duplica el daño; renueva la duración según el presupuesto de una sola instancia.

### 23.4 Sangrado

- Umbral base: **100**.
- Al activarse, inflige un estallido equivalente al **3 % de la Vitalidad máxima** del objetivo.
- En jefes y colosos, el estallido se limita al **1,5 % de la Vitalidad de la barra actual**.
- No tiene daño periódico: es una descarga inmediata.
- El estallido no recibe escalado de arma ni modificadores de crítico del impacto que completó el umbral.

### 23.5 Congelamiento

El congelamiento es un estado de control y vulnerabilidad física. Al activarse, además del canal de daño de hielo ya resuelto por el impacto que completó el umbral, aplica un daño directo moderado y debilita temporalmente la defensa y absorción físicas.

- Umbral base: **100**.
- Daño directo al activarse: **2 % de la Vitalidad máxima** en enemigos comunes, resistentes, élites y mini-jefes; **1 % de la barra de Vitalidad actual** en jefes y colosos.
- El daño adicional no escala con atributos, arma ni crítico y se aplica una sola vez por activación.
- El impacto que completa el umbral se resuelve con las defensas anteriores al congelamiento. El debilitamiento afecta a impactos posteriores.
- Reducción de defensa física plana: **10 %** para enemigos comunes, resistentes, élites y mini-jefes; **5 %** para jefes y colosos.
- Reducción de absorción física: **5 puntos porcentuales** para enemigos comunes, resistentes, élites y mini-jefes; **3 puntos porcentuales** para jefes y colosos. El resultado nunca puede ser inferior a 0 %.
- Duración del debilitamiento: **8 segundos** en enemigos comunes, resistentes, élites y mini-jefes; **5 segundos** en jefes y colosos.
- La reducción afecta exclusivamente a defensa plana y absorción físicas; no reduce defensas ni absorciones elementales.
- Control completo: común **2,0 s**; resistente **1,5 s**; élite **1,0 s**; mini-jefe **0,75 s**.
- Jefes y colosos no quedan inmovilizados por completo: reciben una interrupción breve de **0,4 s** o una reacción equivalente.
- Tras romperse el control, el objetivo obtiene 15 segundos de resistencia al control por congelación.
- Una nueva activación renueva la duración de una sola instancia; no acumula reducciones ni instancias de daño.
- No cancela ataques de jefe que ya hayan superado su punto de compromiso, salvo regla específica del encuentro.

### 23.6 Presupuesto y prevención de abuso

Los presupuestos de veneno y sangrado se calculan por activación, no por tick ni por componente. No pueden duplicarse por dividir un impacto. El daño de estado se registra aparte del daño normal del arma y no consume ni reinicia el techo de 2.500 de los golpes normales.

Las Artes pueden aplicar acumulación adicional si su coste y diseño lo justifican, pero no deben producir activaciones repetidas gratuitas. Muertebendita no aplica automáticamente estados alterados: cualquier efecto asociado debe ser propiedad explícita de una ejecución concreta.

Estos valores son un baseline para simulación y prototipo, pendiente de pruebas con objetivos comunes, resistentes, élites, jefes de varias barras y jugadores de distinta Vitalidad.


## 27. Validación consolidada del sistema de combate

La batería de validación, las comparaciones de arquetipos, la frecuencia teórica de estados, los presupuestos de daño enemigo, las reglas de congelamiento y las limitaciones de la simulación quedan consolidadas en [combat-system-validation-report.md](combat-system-validation-report.md). Ese informe es la referencia de calibración del baseline de prototipo; no declara completado el playtesting ni la validación de IA, animaciones y colisiones.


## 28. Relación entre daño a Vitalidad y presión de Postura

Vitalidad y Postura son canales diferenciados, pero no independientes al resolver un impacto directo. Todo ataque que conecte y aplique daño efectivo a la Vitalidad del objetivo también aplica presión de Postura. Ambos resultados se calculan en paralelo a partir de los datos del movimiento y se aplican al mismo evento de impacto.

- El daño a Vitalidad conserva su fórmula de componentes, defensa, resistencia, afinidad y vulnerabilidad.
- La presión de Postura conserva su propio valor base por movimiento, escalado permitido, mitigación y reglas de respuesta.
- No se convierte el daño de Vitalidad en Postura en proporción 1:1 ni se copia el valor numérico de un canal al otro.
- Un ataque o acción puede aplicar presión de Postura sin daño a Vitalidad si está diseñado como desestabilización, presión defensiva o impacto bloqueado.
- Los ataques directos que no produzcan daño efectivo a Vitalidad por bloqueo, absorción total, inmunidad o regla especial deben seguir la configuración de Postura de esa respuesta; no se presume automáticamente presión cero ni presión completa.
- El daño periódico de estados, daño ambiental y efectos pasivos no generan presión de Postura automáticamente: deben declararlo expresamente.
- Una misma acción no debe contabilizar dos veces la presión por el hecho de afectar ambos canales.

Esta relación corrige cualquier lectura anterior que interpretara la independencia como ausencia de relación causal. La independencia se refiere a las magnitudes, cálculos y consecuencias; no significa que un impacto directo solo pueda afectar a una de ellas.
