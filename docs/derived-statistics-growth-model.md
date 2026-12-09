# Modelo de crecimiento de atributos y estadísticas derivadas

**Proyecto:** Mythical Exodus  
**Estado:** documento histórico de decisiones y evolución. El baseline matemático activo, con presupuestos, límites y simulación, está consolidado en [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md). Las cifras provisionales de este documento se conservan como historial y no deben usarse como parámetros activos cuando difieran del baseline v1.0.  
**Fuentes de diseño:** documentos conversacionales «Diseño del núcleo lógico» actualizados el 27 de noviembre de 2026.  
**Propósito:** consolidar las decisiones recuperadas sin convertir propuestas de balance en reglas aprobadas ni completar con suposiciones los datos que las fuentes no muestran.

## 1. Principios del modelo

1. El personaje tiene ocho atributos primarios: **Vitalidad, Fuerza, Agilidad, Resistencia, Voluntad, Ruptura, Destreza y Armonía**.
2. Cada atributo se desarrolla dentro del intervalo **0–99**.
3. Las estadísticas derivadas se calculan a partir de un punto de partida universal y de las contribuciones de los atributos que las afectan.
4. Las clases no necesitan fórmulas independientes: utilizan el mismo sistema y comienzan con distribuciones iniciales de atributos diferentes.
5. Cada atributo y cada estadística deben poder tener curvas y parámetros propios. No se presupone que una única curva idéntica represente correctamente todos los sectores.
6. La matriz de influencias definida durante el diseño es la autoridad funcional. Este documento no sustituye ni reconstruye las relaciones que no aparecen completas en las fuentes consultadas.
7. La progresión del jugador y la escala de los enemigos son sistemas separados.

## 2. Punto de partida universal y valores base

El origen matemático es un personaje hipotético con los ocho atributos en cero:

\[
A_1=A_2=\cdots=A_8=0
\]

Este personaje no tiene por qué corresponder a una clase jugable. Permite definir valores base independientes de las distribuciones iniciales de cada clase.

La forma general propuesta para una estadística aditiva es:

\[
S=S_0+\sum_{i=1}^{8}C_i(A_i)
\]

Donde:

- \(S_0\): valor base de la estadística cuando todos los atributos están en cero.
- \(C_i(A_i)\): contribución del atributo correspondiente.
- \(S\): valor final de la estadística.

Las estadísticas porcentuales y multiplicativas deben utilizar operaciones adecuadas a su naturaleza; no se sumarán indiscriminadamente como si todas fueran valores planos.

### 2.1 Valores base establecidos en la revisión más reciente

| Estadística | Valor base |
|---|---:|
| Vitalidad máxima | **500 PV** |
| Poder de ataque físico básico | **25** |
| Postura máxima | **100** |
| Recuperación de Postura | **5 % por segundo** |
| Capacidad máxima de carga | **60 unidades** |
| Aura máxima | 0 |
| Maná máximo | 0 |
| Prana máximo | 0 |
| Defensas | 0 |
| Absorciones | 0 % |
| Velocidades y multiplicadores | 1,00 |
| Potencias ofensivas restantes | 0 |
| Bonificaciones de exploración | 0 % |

La fuente indica que los demás valores base aceptados se conservan. Las estadísticas que no aparecen con una cifra en esta tabla no deben recibir valores inventados: necesitan una referencia y calibración propias.

### 2.2 Valores anteriores sustituidos

Una fuente anterior había planteado Vitalidad máxima de 100 PV como referencia inicial. La revisión posterior la sustituyó por **500 PV**.

Por tanto, 100 PV no es el valor base vigente.

## 3. Curva de crecimiento definida en la etapa anterior

Una revisión anterior concretó una función normalizada de tres tramos y fijó el punto de transición entre los dos segmentos lineales en **10**:

\[
F(A)=
\begin{cases}
\dfrac{3A}{139}, & 0\leq A\leq10\\[6pt]
\dfrac{2A+10}{139}, & 10<A\leq30\\[6pt]
1-\dfrac{(99-A)^2}{9591}, & 30<A\leq99
\end{cases}
\]

Donde \(A\) es el valor del atributo y \(F(A)\) representa la fracción normalizada de la contribución máxima alcanzada.

### 3.1 Comportamiento y puntos de referencia

- **0–10:** crecimiento lineal inicial.
- **10–30:** segundo crecimiento lineal, más moderado.
- **30–99:** crecimiento parabólico decreciente.
- La función alcanza 100 % en 99.
- El crecimiento acumulado no retrocede; lo que disminuye es la ganancia marginal.

| Atributo | Contribución alcanzada |
|---:|---:|
| 0 | 0 % |
| 10 | 21,58 % |
| 20 | 35,97 % |
| 30 | 50,36 % |
| 40 | 63,71 % |
| 50 | 74,97 % |
| 60 | 84,14 % |
| 70 | 91,23 % |
| 80 | 96,24 % |
| 90 | 99,16 % |
| 99 | 100 % |

Esta fórmula es una definición matemática concreta de la etapa anterior. La revisión posterior propone una arquitectura más elaborada de soft caps (sección 5); por ello, la fórmula de esta sección debe conservarse como referencia y no declararse automáticamente la curva final vigente para todas las estadísticas.

## 4. Influencias principales y secundarias: propuestas previas

En una etapa anterior se propuso una ponderación de **10:1** entre influencia principal y secundaria:

- Influencia principal: peso 10.
- Influencia secundaria: peso 1.

Para las estadísticas tratadas entonces se propuso:

\[
G=\frac{\sum_i w_iF(A_i)}{\sum_i w_i}
\]

y:

\[
S=S_0+B\cdot G
\]

Donde \(B\) era un presupuesto máximo de crecimiento de la estadística.

La revisión posterior modificó este enfoque: las influencias principales y secundarias deben tener contribuciones independientes y **no están obligadas a compartir un presupuesto máximo común**. Por tanto:

- La ponderación 10:1 queda como propuesta previa pendiente de confirmación, no como regla definitiva.
- El presupuesto de crecimiento igual al valor base queda descartado como restricción general.
- No debe limitarse cada estadística a duplicar su valor base.
- Los máximos de contribución deben definirse por estadística y relación, con curvas y escalas adecuadas.

## 5. Arquitectura posterior propuesta: soft caps inspirados en Elden Ring

La revisión más reciente cambia el objetivo de balance: el crecimiento no debe quedar restringido a que cada estadística alcance como máximo el doble de su valor base.

Se adopta como referencia de diseño la filosofía de *soft caps* de Elden Ring: una estadística puede seguir aumentando hasta el atributo 99, pero la ganancia por punto invertido cambia según el tramo. No se copiarán literalmente los valores de Elden Ring; se adaptará el comportamiento a los ocho atributos y a la matriz de influencias del proyecto.

### 5.1 Tramos propuestos

| Tramo del atributo | Comportamiento propuesto |
|---|---|
| 0–10 | Crecimiento lineal inicial |
| 10–30 | Crecimiento lineal con un ritmo diferente |
| 30–60 | Crecimiento decreciente moderado |
| 60–80 | Crecimiento decreciente pronunciado |
| 80–99 | Crecimiento muy reducido |

Se conserva el inicio del rendimiento decreciente en 30, pero se proponen varios grados de reducción después de ese punto. Esta arquitectura todavía necesita una función matemática concreta, parámetros y simulaciones. No se deben inventar pendientes ni valores intermedios para presentarlos como aprobados.

### 5.2 Curvas especializadas

La revisión indica que cada estadística tendrá su propia curva y sus propios puntos de rendimiento decreciente. También se había establecido que cada uno de los ocho atributos tendría parámetros propios.

Características que deben orientar las curvas de los atributos:

| Atributo | Sectores que debe priorizar |
|---|---|
| Vitalidad | Supervivencia, resistencia física y Postura |
| Fuerza | Ataque físico, carga y potencia |
| Agilidad | Movilidad y velocidad de ejecución |
| Resistencia | Absorción y resistencia a estados |
| Voluntad | Poder ofensivo y efectos especiales |
| Ruptura | Críticos, esquivas y ruptura |
| Destreza | Precisión, eficacia y ejecución |
| Armonía | Maná, poderes elementales y efectos |

Estas prioridades no sustituyen la matriz completa de influencias. Las curvas deben preservar las relaciones principales y secundarias que se definieron en la encuesta original.

## 6. Vitalidad máxima: escala y estado

La relación registrada para Vitalidad máxima incluye los ocho atributos:

| Atributo | Influencia registrada |
|---|---|
| Vitalidad | Principal |
| Fuerza | Secundaria |
| Agilidad | Secundaria |
| Resistencia | Secundaria |
| Voluntad | Secundaria |
| Ruptura | Secundaria |
| Destreza | Secundaria |
| Armonía | Secundaria |

La forma general aditiva se había expresado así:

\[
PV_{\max}=500+\sum_{i=1}^{8}C_i(A_i)
\]

### 6.1 Objetivo provisional de escala

La revisión más reciente propone como objetivo inicial:

- Todos los atributos en 0: **500 PV**.
- Vitalidad en 99 y el resto de atributos en 0: **2.500 PV**.

Los **2.500 PV no son un máximo aprobado**. Son un objetivo provisional de diseño para comenzar el cálculo. Las contribuciones secundarias de los demás atributos se añadirán respetando la matriz y los límites que se definan. No se debe concluir que 2.500 PV sea el máximo total del personaje.

La propuesta anterior de 1.000 PV como máximo matemático queda expresamente descartada por ser demasiado restrictiva para la escala buscada.

## 7. Otras estadísticas con cálculos preliminares

La revisión previa presentó cálculos iniciales que sirven como antecedentes, no como límites definitivos:

### 7.1 Capacidad máxima de carga

- Valor base establecido: **60 unidades**.
- Influencias principales registradas en el cálculo preliminar: Fuerza y Voluntad.
- La propuesta anterior calculaba 120 unidades como máximo al duplicar la base. Ese límite no debe conservarse como regla: el modelo posterior rechaza la duplicación obligatoria de los valores base.

El peso real de armas, armaduras y accesorios no cambia por aumentar la capacidad; cambia la carga que el personaje puede soportar.

### 7.2 Poder de ataque físico básico

- Valor base establecido: **25**.
- Influencias principales registradas en el cálculo preliminar: Fuerza, Voluntad y Destreza.
- El valor 50 propuesto anteriormente como máximo por duplicación de la base no es un límite definitivo.
- Este poder representa el poder ofensivo básico antes de considerar arma, mejoras y movimiento utilizado.

### 7.3 Recuperación de Postura

- Valor base establecido: **5 % por segundo**.
- Influencia principal registrada: Vitalidad.
- Influencia secundaria registrada: Agilidad.
- La propuesta anterior de 10 % por segundo como máximo no es un límite definitivo.
- La recuperación sigue dependiendo de que el personaje no esté recibiendo presión.

Los valores de contribución finales para estas estadísticas deben definirse con el nuevo modelo de curvas y comprobarse mediante simulación.

## 8. Escala independiente de enemigos

La progresión del jugador y las estadísticas de los enemigos deben mantenerse separadas.

- **Jugador:** estadísticas calculadas mediante atributos, equipamiento, efectos y progresión.
- **Enemigos:** estadísticas determinadas por su diseño, categoría, región, dificultad y características particulares.
- **Jefes:** pueden tener valores de Vitalidad, ataque, defensa y Postura muy superiores a los del jugador.
- **Enemigos especiales:** pueden superar incluso los parámetros habituales de los jefes normales.

El límite de 99 de los atributos del jugador no debe convertirse en un techo para las estadísticas de enemigos. Un enemigo podrá tener 10.000, 50.000 o más PV cuando su función de diseño lo justifique. Esos números son ejemplos de escala posible, no valores asignados a enemigos concretos.

## 9. Clases y aplicación de las curvas

Las clases comparten el mismo sistema matemático. Cada clase comienza con una distribución inicial diferente de los ocho atributos; sus estadísticas se calculan aplicando las curvas a esos valores iniciales.

Una expresión general de la etapa inicial era:

\[
S_{\text{clase}}=S_0+\sum_{i=1}^{8}C_i(A_{i,\text{inicial}})
\]

La fórmula final deberá incorporar la arquitectura especializada y los soft caps definidos para cada estadística. No se deben crear fórmulas particulares por clase para compensar curvas generales mal calibradas.

Los valores base no se modificarán para compensar una curva mal diseñada: primero se construye el sistema de crecimiento y después se evalúan sus resultados.

## 10. Auditoría y simulaciones obligatorias

Antes de cerrar el balance, comprobar:

1. Que todas las relaciones de la matriz de influencias estén representadas.
2. Que las influencias principales y secundarias mantengan la jerarquía prevista.
3. Que la suma de muchas influencias secundarias no produzca una estadística desproporcionada.
4. Que invertir en un atributo no se convierta automáticamente en la mejor estrategia para obtener recursos.
5. Que las diferencias entre atributos iniciales de las clases se reflejen correctamente.
6. Que las especializaciones tengan identidad y que las distribuciones equilibradas sigan siendo viables.
7. Que alcanzar 99 en un atributo no vuelva irrelevantes a los demás.
8. Que las curvas tengan continuidad y un comportamiento marginal coherente en sus puntos de transición.
9. Que las estadísticas del jugador y las de los enemigos puedan balancearse independientemente.
10. Que los valores de Vitalidad, daño, Postura y carga sean viables frente a armas, enemigos, jefes y ataques especiales.

La revisión señaló especialmente el riesgo de que **Descubrimiento, obtención de materiales y recolección** reciban tantas influencias secundarias que cualquier inversión de atributos se convierta en una estrategia dominante para conseguir recursos.

## 11. Orden de trabajo

El orden de desarrollo establecido en las fuentes es:

1. Completar y validar los valores base de todas las estadísticas.
2. Definir las curvas especializadas de los ocho atributos.
3. Establecer los límites de influencia principal y secundaria.
4. Construir las fórmulas de cada estadística.
5. Aplicar las distribuciones iniciales de las clases.
6. Simular personajes especializados y equilibrados.
7. Revisar especialmente Vitalidad máxima y su relación con el daño recibido.

La revisión más reciente añade que las simulaciones deben considerar también escalas independientes para enemigos y que no se fijarán máximos arbitrarios antes de validar las curvas.

## 12. Reglas del sistema que este modelo debe respetar

- No hay regeneración automática de Vitalidad.
- No hay regeneración automática de energías.
- No existe una barra de resistencia física.
- Postura es un sistema independiente.

## 13. Historial de decisiones y estado de vigencia

| Tema | Estado actual |
|---|---|
| Ocho atributos primarios y rango 0–99 | Establecido en las fuentes |
| Origen matemático con atributos en 0 | Establecido como método de cálculo |
| Vitalidad base 500 PV | Establecido; sustituye la propuesta anterior de 100 |
| Ataque físico básico base 25 | Establecido |
| Postura máxima base 100 | Establecido |
| Recuperación de Postura base 5 %/s | Establecido |
| Capacidad de carga base 60 unidades | Establecido |
| Aura, Maná y Prana base 0 | Establecido |
| Curva exacta con tramos 0–10, 10–30 y 30–99 | Definida en la etapa anterior |
| Soft caps adicionales 30–60, 60–80 y 80–99 | Propuesta posterior; requiere función matemática |
| Curvas propias por atributo y estadística | Dirección de diseño establecida; parámetros pendientes |
| Ponderación principal/secundaria 10:1 | Propuesta anterior; no definitiva |
| Presupuesto máximo igual al valor base | Enfoque anterior descartado como restricción general |
| Vitalidad en 99 y demás atributos en 0: objetivo 2.500 PV | Objetivo provisional, no máximo aprobado |
| Máximo anterior de Vitalidad 1.000 PV | Descartado |
| Capacidad máxima de carga 120 | Resultado preliminar descartado como límite |
| Ataque físico máximo 50 | Resultado preliminar descartado como límite |
| Recuperación de Postura máxima 10 %/s | Resultado preliminar descartado como límite |
| Escala de estadísticas de enemigos independiente | Dirección de diseño establecida |

## 14. Pendientes explícitos

No implementar como reglas definitivas hasta resolver:

- La fórmula matemática concreta de las nuevas curvas con soft caps.
- Los parámetros y puntos de transición de cada atributo y estadística.
- Los máximos de contribución de cada relación principal y secundaria.
- La confirmación o sustitución de la ponderación 10:1.
- Los valores base aún no cuantificados, incluidas las estadísticas de carga por categoría.
- Los límites y escalas de Aura, Maná y Prana.
- Los límites de estadísticas ofensivas, defensivas, Postura, estados alterados, movilidad, Artes y exploración.
- La fórmula de combinación de contribuciones, incluyendo operaciones aditivas, porcentuales y multiplicativas.
- La normalización y el tratamiento de atributos iniciales de clase.
- Los parámetros y escalas propios de enemigos y jefes.
- Las simulaciones de balance para distribuciones especializadas, equilibradas y extremas.

**Criterio de cierre:** las decisiones expresamente establecidas se conservan; las fórmulas y cifras identificadas como propuestas permanecen provisionales. Ningún ejemplo de escala ni máximo preliminar debe convertirse en regla de juego sin validación y aprobación.


---

# Anexo A — Recuperación documental y matriz completa de influencias
**Fecha de consolidación:** 2026-12-03  
**Fuentes:** exportación de conversaciones del proyecto, especialmente «Diseño del núcleo lógico» (chats 28–33), y decisiones recuperadas de las sesiones anteriores.  
**Propósito del anexo:** incorporar la matriz que el jugador respondió en la encuesta, registrar las reglas posteriores de Postura y aclarar qué cálculos anteriores siguen siendo solo propuestas.

Este anexo complementa el documento. Cuando una cifra o una relación de la matriz literal contradiga una interpretación resumida anterior, prevalece la matriz literal y la decisión expresa del jugador. Las propuestas antiguas se conservan como historial, no como reglas aprobadas.

## A.1. Estado del modelo de contribuciones

La encuesta establece qué atributos influyen en cada estadística y si la relación es **Principal** o **Secundaria**. No establece por sí sola coeficientes, presupuestos ni máximos.

El modelo de trabajo posterior a la ponderación normalizada 10:1 es el de **contribuciones independientes por relación**:

\[
S = S_0 + \sum_i C_i(A_i, r_i)
\]

Donde:
- \(S_0\) es el valor base.
- \(A_i\) es el valor del atributo que interviene.
- \(r_i\) identifica la relación Principal o Secundaria.
- \(C_i\) es la contribución específica que debe calibrarse para esa estadística y esa relación.

La clasificación Principal/Secundaria expresa jerarquía funcional, pero no autoriza a asumir automáticamente una proporción 10:1. Cada contribución necesita su presupuesto y curva, y las estadísticas porcentuales o multiplicativas requieren una composición adecuada a su naturaleza.

La curva por tramos lineales y parabólico-decreciente documentada en la sección 3 queda como referencia matemática anterior. El requisito de diseño confirmado es:
- crecimiento inicial lineal;
- un segundo tramo de ritmo constante diferente;
- rendimiento marginal decreciente a partir del atributo 30;
- ganancia acumulada no decreciente;
- máximo de atributo 99.

El punto 10 como transición entre los dos tramos lineales fue una elección de modelado de la propuesta anterior, no una condición que el jugador haya fijado como inamovible. La fórmula concreta y su continuidad deben revisarse antes de declararlas definitivas. Las divisiones posteriores 30–60, 60–80 y 80–99 son una propuesta de subdivisión de soft caps, no una decisión aprobada.

## A.2. Matriz literal completa de relaciones

Las listas siguientes reproducen las selecciones del jugador. No se eliminan influencias secundarias por parecer redundantes ni se añaden relaciones por inferencia.

### A.2.1. Vitalidad

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Principal |
| Aura máxima | Principal |
| Defensa física | Principal |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción física | Principal |
| Absorción de fuego | Secundaria |
| Absorción de hielo | Secundaria |
| Absorción eléctrica | Secundaria |
| Absorción de luz | Secundaria |
| Absorción de oscuridad | Secundaria |
| Postura máxima | Principal |
| Recuperación de postura | Principal |
| Estabilidad postural | Principal |
| Resistencia a la ruptura de postura | Secundaria |
| Resistencia al veneno | Secundaria |
| Resistencia al sangrado | Secundaria |
| Acumulación de veneno | Secundaria |
| Acumulación de sangrado | Secundaria |
| Eficacia de recolección | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Descubrimiento de objetos | Secundaria |

Otras estadísticas: ninguna.

### A.2.2. Fuerza

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Aura máxima | Secundaria |
| Poder de ataque físico | Principal |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Defensa física | Secundaria |
| Estabilidad postural | Secundaria |
| Resistencia a la ruptura de postura | Secundaria |
| Resistencia al sangrado | Secundaria |
| Acumulación de sangrado | Secundaria |
| Capacidad máxima de carga | Principal |
| Capacidad de carga de armas | Principal |
| Capacidad de carga de armaduras | Principal |
| Capacidad de carga de accesorios | Principal |
| Potencia de Artes | Principal |
| Velocidad de ataque | Secundaria |
| Potencia de ruptura | Secundaria |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.3. Agilidad

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Prana máximo | Principal |
| Recuperación de postura | Secundaria |
| Resistencia al congelamiento | Secundaria |
| Acumulación de congelamiento | Secundaria |
| Velocidad de movimiento | Principal |
| Velocidad de carrera | Principal |
| Velocidad de esquiva | Principal |
| Distancia de esquiva | Principal |
| Velocidad de salto | Principal |
| Altura de salto | Principal |
| Velocidad de ataque | Principal |
| Velocidad de lanzamiento de Artes | Principal |
| Velocidad de recuperación de acciones | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.4. Resistencia

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Defensa física | Secundaria |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción física | Principal |
| Absorción de fuego | Principal |
| Absorción de hielo | Principal |
| Absorción eléctrica | Principal |
| Absorción de luz | Principal |
| Absorción de oscuridad | Principal |
| Postura máxima | Secundaria |
| Resistencia al veneno | Principal |
| Resistencia al sangrado | Principal |
| Resistencia al congelamiento | Principal |
| Acumulación de veneno | Principal |
| Acumulación de sangrado | Principal |
| Acumulación de congelamiento | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.5. Voluntad

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Maná máximo | Secundaria |
| Poder de ataque físico | Principal |
| Poder de ataque de fuego | Principal |
| Poder de ataque de hielo | Principal |
| Poder de ataque eléctrico | Principal |
| Poder de ataque de luz | Principal |
| Poder de ataque de oscuridad | Principal |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Resistencia al sangrado | Principal |
| Resistencia al veneno | Principal |
| Acumulación de veneno | Principal |
| Acumulación de sangrado | Principal |
| Capacidad máxima de carga | Principal |
| Potencia de Artes | Principal |
| Potencia de efectos especiales | Principal |
| Duración de efectos aplicados | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.6. Ruptura

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Velocidad de esquiva | Principal |
| Distancia de esquiva | Principal |
| Precisión de ataques | Principal |
| Potencia de ruptura | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.7. Destreza

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Prana máximo | Secundaria |
| Poder de ataque físico | Principal |
| Estabilidad postural | Secundaria |
| Velocidad de ataque | Secundaria |
| Velocidad de lanzamiento de Artes | Secundaria |
| Velocidad de recuperación de acciones | Secundaria |
| Precisión de ataques | Principal |
| Potencia de ruptura | Principal |
| Eficacia de Artes | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

### A.2.8. Armonía

| Estadística | Relación |
|---|---|
| Vitalidad máxima | Secundaria |
| Maná máximo | Principal |
| Poder de ataque de fuego | Principal |
| Poder de ataque de hielo | Principal |
| Poder de ataque eléctrico | Principal |
| Poder de ataque de luz | Principal |
| Poder de ataque de oscuridad | Principal |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción de fuego | Principal |
| Absorción de hielo | Principal |
| Absorción eléctrica | Principal |
| Absorción de luz | Principal |
| Absorción de oscuridad | Principal |
| Potencia de Artes | Principal |
| Potencia de efectos especiales | Principal |
| Duración de efectos aplicados | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

Otras estadísticas: ninguna.

## A.3. Lectura consolidada de las relaciones más importantes

Esta sección resume la matriz sin reemplazarla:

| Estadística | Influencias principales | Influencias secundarias |
|---|---|---|
| Vitalidad máxima | Vitalidad | Fuerza, Agilidad, Resistencia, Voluntad, Ruptura, Destreza, Armonía |
| Aura máxima | Vitalidad | Fuerza |
| Maná máximo | Armonía | Voluntad |
| Prana máximo | Agilidad | Destreza |
| Poder de ataque físico | Fuerza, Voluntad, Destreza | — |
| Ataques elementales (fuego, hielo, electricidad, luz y oscuridad) | Voluntad, Armonía | — |
| Poder de ataque crítico | Fuerza, Voluntad, Ruptura | — |
| Potencia de contraataque | Fuerza, Voluntad, Ruptura | — |
| Potencia de Artes | Fuerza, Voluntad, Armonía | — |
| Eficacia de Artes | Destreza | — |
| Absorción física | Vitalidad, Resistencia | — |
| Absorciones elementales | Resistencia, Armonía | Vitalidad (secundaria) |
| Capacidad máxima de carga | Fuerza, Voluntad | — |
| Velocidad y movilidad | Agilidad (según estadística); Ruptura influye en velocidad/distancia de esquiva | Destreza no figura en estas relaciones de la encuesta |
| Descubrimiento de objetos | — | Los ocho atributos |
| Probabilidad de obtener materiales | — | Los ocho atributos |
| Eficacia de recolección | — | Los ocho atributos |

La tabla es un índice de lectura. Para determinar cada influencia exacta debe consultarse la matriz completa de A.2.

## A.4. Vitalidad máxima: reevaluación obligatoria

El jugador señaló expresamente: **«Los límites de la vida máxima hay que revalorarlos»**.

Consecuencias:
- Se mantiene como valor base confirmado **500 PV**.
- La Vitalidad es la influencia Principal.
- Los otros siete atributos son influencias Secundarias.
- El objetivo provisional de 2.500 PV descrito en la sección 6 no debe tratarse como máximo aprobado ni como límite definitivo.
- La propuesta anterior de 1.000 PV está descartada.
- Hay que volver a calcular la escala total considerando la acumulación de siete contribuciones secundarias, las curvas independientes y los perfiles extremos de atributos.
- El resultado debe probarse frente al daño de armas, enemigos, jefes y ataques especiales, así como frente a la duración deseada de los combates.

No se debe cerrar el máximo de Vitalidad hasta completar esas simulaciones.

## A.5. Postura: reglas consolidadas del chat 30

Postura es un recurso independiente. **No existe una barra de resistencia física o stamina.** El modelo de Postura debe aplicarse tanto al jugador como a los enemigos, salvo que una regla de criatura indique una excepción explícita.

### A.5.1. Valores base

| Parámetro | Valor |
|---|---:|
| Postura máxima base | 100 |
| Recuperación normal base | 5 % de la Postura máxima por segundo |
| Recuperación bajo presión base | 0,5 % de la Postura máxima por segundo |

La recuperación normal puede recibir la influencia de Vitalidad (Principal) y Agilidad (Secundaria), de acuerdo con la matriz. La recuperación bajo presión no recibe las bonificaciones de recuperación normal.

### A.5.2. Recuperación normal y presión

- Cuando un personaje no está bajo presión, recupera Postura automáticamente.
- Bajo presión, la recuperación es mucho más lenta: la base es 0,5 % de la Postura máxima por segundo.
- La recuperación bajo presión no se incrementa con las bonificaciones que afectan la recuperación normal.
- Los enemigos también recuperan Postura cuando dejan de estar presionados.
- La recuperación se reduce cuando disminuye la Vitalidad.

### A.5.3. Penalización continua por Vitalidad baja

Por encima del 80 % de Vitalidad no hay penalización. Por debajo de ese umbral, la recuperación conservada disminuye un 10 % multiplicativamente por cada tramo equivalente a cinco puntos porcentuales de Vitalidad. El comportamiento debe ser continuo, no una sucesión de escalones.

La función recuperada para representar esa regla es:

\[
M(V)=
\begin{cases}
1, & V\geq 0.8\\
0.9^{20(0.8-V)}, & V<0.8
\end{cases}
\]

Donde \(V\) es la fracción de Vitalidad actual respecto de la máxima.

Las recuperaciones efectivas quedan:

\[
R_n(V)=R_{n,base}\cdot M(V)
\]

\[
R_p(V)=0.005\cdot M(V)
\]

Aquí \(R_n\) es la recuperación normal y \(R_p\) la recuperación bajo presión. La segunda conserva su base del 0,5 %/s y no recibe las bonificaciones de la recuperación normal.

Puntos de referencia del multiplicador:
| Vitalidad actual | Recuperación conservada |
|---:|---:|
| 80 % | 100 % |
| 75 % | 90 % |
| 70 % | 81 % |
| 60 % | 65,61 % |
| 50 % | 53,14 % |
| 40 % | 43,05 % |
| 20 % | 28,24 % |
| 0 % | 18,53 % |

### A.5.4. Ruptura y ejecución

- Cuando la Postura llega a cero, la guardia se rompe y el objetivo queda vulnerable a una ejecución.
- Llegar a cero de Vitalidad equivale a perder una vida.
- Enemigos con varias vidas deben ser ejecutados tantas veces como vidas tengan.
- La ejecución elimina toda la Vitalidad restante de la vida actual.
- En enemigos resistentes a Muertebendita, cada ejecución consume una barra completa de Vitalidad; su única barra de Postura se reinicia después de cada ejecución.

La recuperación de Postura y la resistencia a la ruptura son estadísticas distintas: la primera determina la recuperación temporal; la segunda pertenece a la defensa contra la ruptura y tiene su propia influencia en la matriz.

## A.6. Absorción y defensas

- La absorción reduce el daño recibido y es distinta de la defensa.
- La matriz asigna la absorción física a Vitalidad (Principal) y Resistencia (Principal).
- Las absorciones elementales reciben Resistencia (Principal), Armonía (Principal) y Vitalidad (Secundaria).
- La absorción total obtenida por medios ordinarios no puede superar **60 %**. Los escudos constituyen la excepción indicada en el diseño.
- Las defensas elementales reciben influencias secundarias de Vitalidad y Resistencia, además de las relaciones específicas de Armonía indicadas en la matriz.
- Las defensas y las absorciones no deben confundirse ni combinarse como una única estadística.

El límite del 60 % se refiere a la absorción total por medios ordinarios; no significa que cada tipo de absorción individual pueda sumar libremente hasta 60 % sin comprobar el total.

## A.7. Carga y movilidad

- El peso real del equipo no cambia al subir atributos.
- Los atributos aumentan la capacidad máxima de carga, no reducen el peso intrínseco de armas, armaduras o accesorios.
- La capacidad máxima de carga tiene base de **60 unidades**.
- Fuerza y Voluntad son influencias Principales sobre capacidad máxima, y también sobre las capacidades de carga de armas, armaduras y accesorios según la encuesta.
- La clasificación de carga propuesta para balance es:
  - Ligera: 0–30 % de la capacidad.
  - Media: más de 30 % y hasta 70 %.
  - Pesada: más de 70 % y hasta 100 %.
  - Sobrecarga: más de 100 %.
- Las penalizaciones concretas de movimiento, carrera, esquiva y salto según categoría siguen pendientes de calibración. La clasificación anterior no debe confundirse con una tabla de penalizaciones aprobada.

La movilidad se distribuye entre estadísticas diferenciadas: velocidad de movimiento, velocidad de carrera, velocidad de esquiva, distancia de esquiva, velocidad de salto y altura de salto. Agilidad es Principal en ellas. Ruptura también influye de forma Principal en velocidad y distancia de esquiva.

## A.8. Reservas de energía y regeneración

- No hay regeneración pasiva de Aura, Maná ni Prana.
- Las tres reservas se restauran al 100 % en los puntos de descanso/subida de nivel; también pueden existir consumibles.
- Aura máxima: Vitalidad (Principal), Fuerza (Secundaria).
- Maná máximo: Armonía (Principal), Voluntad (Secundaria).
- Prana máximo: Agilidad (Principal), Destreza (Secundaria).
- Las energías superiores son:
  - Energía natural: Maná + Aura.
  - Poder astral: Maná + Prana.
  - Energía abisal: Prana + Aura.
- La capacidad máxima de cada energía superior equivale a una cuarta parte de la suma de las dos reservas básicas que la componen.
- El acceso a cada energía superior se desbloquea mediante la misión correspondiente de especialización.
- Las fórmulas exactas de crecimiento de las reservas y su implementación siguen pendientes de presupuestos y curvas.

## A.9. Estadísticas de exploración y economía

La encuesta registra influencias Secundarias de los ocho atributos sobre:
- Descubrimiento de objetos.
- Probabilidad de obtener materiales.
- Eficacia de recolección.

Estas relaciones se conservan. El riesgo de acumulación excesiva es una cuestión de balance, no una razón para borrar influencias elegidas. Cada una necesita límites, presupuestos y pruebas para evitar que una distribución de atributos se convierta en la mejor estrategia universal de obtención de recursos.

La economía del juego mantiene la regla de que la moneda equivalente a Almas se obtiene por servicios, comercio, combate, exploración, logros, jefes y enemigos; no se genera por recolectar materiales ni por fabricar objetos.

## A.10. Reglas de progresión relacionadas

- Cada uno de los ocho atributos tiene un máximo de 99.
- El coste de subir de nivel depende del nivel general del personaje, no del atributo concreto ni de la clase.
- La curva de coste aprobada se redujo un 10 % respecto a la curva original: coste nuevo = 90 % del coste original, redondeado al entero más cercano. La curva original se conserva como referencia.
- El diseño de nivel máximo global se ha discutido como 752 o 753 según la suma de los valores iniciales de atributos. La cifra exacta debe confirmarse mediante suma de la distribución inicial aprobada; no fijarla en este documento como resuelta.
- El jugador no regenera automáticamente Vitalidad ni energías durante exploración o combate.

## A.11. Criterios de validación añadidos

Antes de cerrar las fórmulas, ejecutar al menos estas pruebas:

1. **Atributo aislado:** cada atributo en 99 y los otros siete en 0.
2. **Perfil equilibrado:** ocho atributos con valores comparables.
3. **Perfiles de clase:** aplicar las distribuciones iniciales reales de todas las clases.
4. **Acumulación secundaria:** ocho atributos altos para evaluar las estadísticas que reciben ocho influencias secundarias.
5. **Extremos de Vitalidad:** verificar 500 PV base, crecimiento de Vitalidad y aportes de los siete atributos secundarios.
6. **Postura:** probar recuperación normal, recuperación bajo presión y penalización continua a distintos porcentajes de Vitalidad.
7. **Defensa/absorción:** comprobar el límite global de absorción ordinaria del 60 %, manteniendo la excepción de escudos.
8. **Carga:** verificar que el peso equipado no cambia y que solo cambia la capacidad y sus efectos de movilidad.
9. **Especialización:** comprobar que invertir intensamente en un atributo ofrece ventajas claras, pero no convierte a los demás en irrelevantes.
10. **Exploración:** comprobar que las ocho influencias secundarias de descubrimiento, materiales y recolección no crean una estrategia dominante.
11. **Combate:** validar Vitalidad, daño, Postura, defensas y movilidad contra enemigos comunes, resistentes y jefes.
12. **Consistencia matemática:** verificar continuidad de cada curva y el comportamiento de su ganancia marginal en cada transición.

## A.12. Registro actualizado de decisiones y pendientes

| Elemento | Estado |
|---|---|
| Ocho atributos, cada uno con máximo 99 | Establecido |
| Matriz completa Principal/Secundaria del anexo A.2 | Selección literal del jugador; fuente de verdad |
| Vitalidad máxima base 500 PV | Confirmado |
| Ataque físico básico base 25 | Confirmado |
| Postura máxima base 100 | Confirmado |
| Recuperación normal base 5 %/s | Confirmado |
| Recuperación bajo presión base 0,5 %/s | Regla recuperada del chat 30 |
| Capacidad máxima de carga base 60 | Confirmado |
| Aura, Maná y Prana base 0 | Confirmado |
| Curva con dos tramos lineales y rendimiento decreciente desde 30 | Requisito de diseño confirmado |
| Transición exacta en 10 entre los tramos lineales | Elección anterior de modelado; revisable |
| Fórmula concreta de curva de la sección 3 | Referencia anterior; requiere auditoría matemática |
| Soft caps 30–60, 60–80 y 80–99 | Propuesta; pendiente de validación |
| Contribuciones independientes por relación | Modelo de trabajo posterior |
| Ponderación normalizada 10:1 | Propuesta anterior; no asumir como regla |
| Presupuestos y máximos por estadística y relación | Pendientes |
| Límite de Vitalidad máxima | Revaluación expresa pendiente |
| Objetivo provisional de 2.500 PV con Vitalidad 99 aislada | No aprobado como máximo |
| Recuperación bajo presión no recibe bonificaciones normales | Regla recuperada |
| Penalización continua por Vitalidad inferior a 80 % | Regla recuperada; fórmula de implementación documentada |
| Absorción ordinaria total máxima 60 %, con excepción de escudos | Regla establecida |
| Peso real del equipo no cambia con atributos | Regla establecida |
| Categorías de carga y penalizaciones de movilidad | Categorías propuestas; penalizaciones pendientes |
| Sin regeneración pasiva de Vitalidad ni energías | Regla establecida |
| Energías superiores y fórmula de capacidad de 1/4 de la suma de dos energías básicas | Regla establecida |
| Nivel máximo global 752/753 | Pendiente de verificación exacta |

**Criterio de autoridad:** la matriz de A.2 conserva exactamente las selecciones del jugador. Este documento registra las reglas y las propuestas, pero no convierte una propuesta matemática en balance aprobado. Los coeficientes, presupuestos, máximos y curvas finales deben calcularse y simularse antes de implementarse.


## Actualización — propuesta de cinco tramos

La arquitectura posterior de cinco intervalos cuenta ahora con una propuesta matemática y una simulación inicial separadas en [Propuesta de curvas y simulación de estadísticas derivadas](derived-statistics-curve-proposal-and-simulation.md). Sus pesos son candidatos de calibración, no parámetros aprobados. Las curvas ofensivas v1.0 del código permanecen intactas.
