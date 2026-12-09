# Propuesta de curvas de crecimiento y simulación inicial — Mythical Exodus

**Estado:** propuesta histórica de curva y simulación. Su perfil de cinco tramos fue adoptado como curva de referencia DerivedStatsCurve.V1; los presupuestos, límites y resultados activos están consolidados en [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md). Los presupuestos provisionales de este documento quedan sustituidos por ese baseline.  
**Fecha:** 2026-12-06.  
**Autoridad funcional:** `derived-statistics-authoritative-matrix.md`.  
**Separación de modelos:** esta propuesta no sustituye las curvas ofensivas v1.0 ni cambia sus resultados.

## 1. Objetivo

Formalizar una arquitectura de curvas que respete los cinco intervalos acordados para las estadísticas derivadas:

- 0–10: crecimiento lineal inicial.
- 10–30: crecimiento lineal a otro ritmo.
- 30–60: rendimiento decreciente moderado.
- 60–80: rendimiento decreciente pronunciado.
- 80–99: crecimiento muy reducido.

La curva debe ser continua, monótona y configurable. Los puntos de transición cambian la ganancia marginal, no el valor acumulado de golpe.

## 2. Separación obligatoria de tres capas

1. **Atributo:** valor primario invertido por el jugador, entre 1 y 99 en personajes jugables.
2. **Curva normalizada:** fracción entre 0 y 1 que representa cuánto de una contribución concreta se ha alcanzado.
3. **Presupuesto de contribución:** magnitud máxima que una relación atributo→estadística puede aportar a esa estadística.

La curva no decide qué estadística modifica un atributo. Esa relación procede exclusivamente de la matriz autoritativa. Tampoco decide por sí sola cuántos PV, puntos de defensa o unidades de carga se ganan: eso depende del presupuesto propio de cada relación.

## 3. Curva de referencia de cinco tramos

Como primer perfil de simulación se propone la siguiente secuencia de pesos marginales:

| Tramo | Intervalo | Peso marginal relativo |
|---|---:|---:|
| 1 | 0–10 | 1,00 |
| 2 | 10–30 | 0,75 |
| 3 | 30–60 | 0,45 |
| 4 | 60–80 | 0,25 |
| 5 | 80–99 | 0,10 |

Estos pesos son parámetros iniciales de prueba, no valores aprobados. Su significado es relativo: un punto de atributo dentro del primer tramo aporta diez veces lo que aporta un punto dentro del último tramo, antes de aplicar el presupuesto de la relación.

La suma ponderada máxima es:

\[
W=10(1)+20(0.75)+30(0.45)+20(0.25)+19(0.10)=45.4
\]

Definimos los pesos \(w=[1,0.75,0.45,0.25,0.10]\), los inicios \(b=[0,10,30,60,80]\) y los finales \(e=[10,30,60,80,99]\). La curva de referencia es:

\[
F(A)=\frac{1}{45.4}\sum_{k=1}^{5}
w_k\,\max(0,\min(A,e_k)-b_k)
\]

para \(0\leq A\leq99\).

La función es continua en 10, 30, 60 y 80; monótona creciente; y satisface \(F(0)=0\), \(F(99)=1\).

### 3.1 Resultado de la simulación de referencia

| Atributo | Contribución normalizada |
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

La ganancia marginal por punto, expresada como fracción de la contribución máxima, es:

| Tramo | Ganancia por punto |
|---|---:|
| 0–10 | 2,2026 % |
| 10–30 | 1,6520 % |
| 30–60 | 0,9912 % |
| 60–80 | 0,5507 % |
| 80–99 | 0,2203 % |

La curva alcanza aproximadamente el 55 % de su contribución máxima en 30, el 84,8 % en 60 y el 95,8 % en 80. Esto reproduce la intención de soft caps sin detener el crecimiento antes de 99.

## 4. No convertir el perfil de referencia en una curva universal

El perfil anterior sirve para comprobar la arquitectura. La especificación final debe permitir curvas distintas por estadística y por relación atributo→estadística.

Cada relación tendrá, como mínimo:

- Identificador del atributo.
- Identificador de la estadística.
- Categoría Principal o Secundaria, según la matriz.
- Perfil de curva o pesos marginales propios.
- Presupuesto máximo de contribución propio.
- Unidad y operación de aplicación.
- Política de límites y redondeo.

No se fija una relación universal como Principal = 10× Secundaria. La categoría es semántica y el presupuesto numérico se calibrará por estadística. Dos influencias principales tampoco tienen que aportar lo mismo si sus estadísticas y unidades son diferentes.

La fórmula aditiva general, cuando corresponda, será:

\[
S=S_0+\sum_i M_i\,F_i(A_i)
\]

donde \(M_i\) es el presupuesto específico de la relación y \(F_i\) su curva. Para porcentajes, multiplicadores, probabilidades, velocidades y magnitudes espaciales se definirán operaciones apropiadas; no se sumarán todas las estadísticas como valores planos.

## 5. Compatibilidad con los valores base y clases

El origen matemático de los valores base continúa siendo el personaje hipotético con todos los atributos en cero. Los personajes jugables comienzan con atributos entre 4 y 6, por lo que su contribución derivada ya será superior al origen.

Distribuciones iniciales recuperadas:

| Atributo | Espadachín Mágico | Guerrero | Segador |
|---|---:|---:|---:|
| Vitalidad | 5 | 6 | 4 |
| Fuerza | 6 | 6 | 4 |
| Agilidad | 5 | 4 | 6 |
| Resistencia | 4 | 6 | 4 |
| Voluntad | 4 | 5 | 6 |
| Ruptura | 5 | 5 | 6 |
| Destreza | 6 | 4 | 5 |
| Armonía | 6 | 4 | 5 |
| **Suma inicial** | **41** | **40** | **40** |

Aplicando solo el perfil normalizado de referencia (todavía sin presupuestos de contribución), los resultados por atributo son:

| Clase | F(atributos iniciales), en el orden de la tabla |
|---|---|
| Espadachín Mágico | 11,01; 13,22; 11,01; 8,81; 8,81; 11,01; 13,22; 13,22 % |
| Guerrero | 13,22; 13,22; 8,81; 13,22; 11,01; 11,01; 8,81; 8,81 % |
| Segador | 8,81; 8,81; 13,22; 8,81; 13,22; 13,22; 11,01; 11,01 % |

La suma de curvas normalizadas es 90,31 % para Espadachín Mágico y 88,11 % para Guerrero y Segador. **No es una puntuación de poder ni permite comparar clases directamente**, porque cada estadística usa un conjunto diferente de relaciones y presupuestos. Solo comprueba que las distribuciones iniciales se procesan sin discontinuidades ni valores inválidos.

## 6. Aplicación prioritaria: Vitalidad máxima

La matriz establece:

- Vitalidad → Vitalidad máxima: Principal.
- Fuerza, Agilidad, Resistencia, Voluntad, Ruptura, Destreza y Armonía → Vitalidad máxima: Secundaria.

El valor base confirmado es 500 PV. La revisión de diseño planteó 2.500 PV como objetivo provisional cuando Vitalidad alcanza 99 y los otros siete atributos permanecen en cero. No es un máximo total aprobado.

Una forma de conservar ese objetivo provisional es:

\[
PV_{max}=500+2000F_{V,PV}(Vitalidad)
+\sum_{j\in secundarios}M_{j,PV}F_{j,PV}(A_j)
\]

Con Vitalidad 99 y los otros atributos en cero, el resultado es 2.500 PV. Las siete contribuciones secundarias siguen abiertas y deben calibrarse en conjunto; no se asignan cifras en este documento porque la observación original pide reevaluar los límites de vida máxima y todavía no existe una escala de daño/encuentros validada para fijarlas.

Pruebas obligatorias para esta estadística:

1. Todos los atributos en cero: 500 PV.
2. Vitalidad 99 y secundarios en cero: 2.500 PV bajo el objetivo provisional.
3. Cada atributo secundario a 99 por separado: incremento positivo y acotado según su presupuesto.
4. Los siete secundarios a 99 simultáneamente: suma dentro del objetivo de balance que se determine tras simular daño, curación y duración de encuentros.
5. Ninguna contribución secundaria debe superar la principal por defecto ni se debe imponer una relación fija sin calibración.

## 7. Relación con las curvas ofensivas v1.0 del código

El código actual contiene `AttributeScalingCurve` y `AttributeScalingCurveSet.Version1` en `src/MythicalExodus.Domain/Statistics/AttributeScalingCurve.cs`.

Ese perfil:

- trabaja sobre atributos jugables 1–99;
- tiene cuatro segmentos 1–25, 26–50, 51–75 y 76–99;
- utiliza pesos distintos por atributo;
- se consume en el cálculo ofensivo actual.

No debe reemplazarse con esta propuesta. El modelo de cinco tramos es una familia nueva para las estadísticas derivadas de la matriz. Cuando se implemente, deberá tener identidad/versionado separado para no cambiar accidentalmente el balance ofensivo v1.0.

## 8. Resultado de las comprobaciones matemáticas

Para el perfil de referencia:

- Dominio válido: 0–99.
- Valor inicial: 0 en A=0.
- Valor final: 1 en A=99.
- Monotonía: sí, todos los pesos son positivos.
- Continuidad: sí, en los cuatro puntos de transición.
- Rendimiento marginal: decrece en cada tramo.
- Crecimiento hasta 99: sí, no existe hard cap antes de 99.
- Saltos en el valor acumulado en las transiciones: ninguno.

Estas comprobaciones demuestran coherencia matemática de la curva candidata; **no demuestran todavía el balance jugable**. El balance depende de los presupuestos \(M_i\), las unidades, el equipo, los modificadores, las armas, los enemigos y la duración de los encuentros.

## 9. Próxima secuencia de calibración

1. Aprobar o modificar el perfil de cinco tramos.
2. Definir presupuestos de contribución por estadística y relación.
3. Calibrar Vitalidad máxima y las tres reservas básicas.
4. Calibrar Postura máxima, Estabilidad, Resistencia a la ruptura y Recuperación como cuatro estadísticas distintas.
5. Calibrar ataque, defensa, absorciones, críticos, contraataques y ruptura.
6. Calibrar movilidad, carga, Artes, efectos y exploración.
7. Ejecutar simulaciones de personajes especializados, híbridos y equilibrados; niveles iniciales, intermedios y 99; equipo ligero/pesado; enemigos normales, élites y jefes.
8. Ajustar presupuestos y curvas sin cambiar la matriz de influencias.
9. Solo después de validar el balance, implementar el calculador central y conectarlo a los consumidores.

## 10. Restricciones para la implementación

- No modificar `AttributeScalingCurveSet.Version1` ni el daño ofensivo v1.0 en esta fase.
- No inferir relaciones fuera de la matriz autoritativa.
- No sumar estadísticas de unidades diferentes en un mismo presupuesto.
- No confundir Estabilidad postural con Resistencia a la ruptura.
- No introducir regeneración pasiva de Vitalidad, Aura, Maná o Prana.
- No añadir una estadística de resistencia física.
- No convertir valores provisionales en límites aprobados.
- Toda curva y presupuesto deben ser configurables, deterministas y probados.


## 11. Contraste con las fórmulas de combate existentes

La revisión del modelo matemático y los calculadores actuales revela tres puntos que deben resolverse antes de conectar las estadísticas derivadas:

### 11.1 Vitalidad máxima

La sección 4 de `combat-mathematical-model.md` todavía expresa la Vitalidad máxima como función de la estadística Vitalidad. La matriz autoritativa amplía esa relación: Vitalidad es Principal y los otros siete atributos son Secundarios.

La fórmula antigua no debe seguir siendo la autoridad. La futura derivación deberá consumir la matriz completa y aplicar los presupuestos específicos de cada relación, sin eliminar las contribuciones secundarias.

### 11.2 Voluntad y potencia ofensiva

La matriz declara a Voluntad como influencia Principal sobre Poder de ataque físico y sobre los cinco poderes de ataque elementales. El cálculo ofensivo actual aplica Voluntad como multiplicador universal independiente, con máximo v1.0 de +15 %, mientras que Fuerza/Destreza/Armonía pueden ser coeficientes directos según el componente.

Al implementar la matriz, debemos conservar una sola ruta efectiva para la contribución de Voluntad a cada tipo de ataque. No se debe sumar un presupuesto de Voluntad al poder derivado y volver a multiplicar por el bono universal si ambos representan el mismo beneficio. La decisión debe quedar explícita en la definición de cada estadística y en el contrato del calculador.

### 11.3 Defensa y Resistencia

El cálculo defensivo actual deriva una contribución porcentual de Resistencia, limitada por perfil a un máximo de 20 % por tipo, y combina equipo/estado. La matriz también asigna influencias a Vitalidad, Fuerza y Armonía para distintas defensas y absorciones.

La integración debe distinguir:
- defensa plana;
- resistencia porcentual;
- absorción;
- vulnerabilidad;
- inmunidad.

No se debe sumar la contribución de Vitalidad/Fuerza/Armonía como si todas fueran resistencia porcentual, ni duplicar la contribución de Resistencia ya aplicada por el calculador actual. Los perfiles y operaciones deben especificar a cuál salida contribuye cada relación.

### 11.4 Curvas de combate existentes

`AttributeScalingCurveSet.Version1` conserva sus cuatro tramos 1–25, 26–50, 51–75 y 76–99, y los pesos particulares por atributo. Es una curva ya consumida por combate y queda fuera del alcance de esta propuesta. La curva candidata de cinco tramos tendrá un contrato y versionado independientes.

## 12. Estado de esta etapa

**Completado:** definición de una curva candidata, comprobaciones de continuidad/monotonía, tabla de resultados normalizados, simulación de distribuciones iniciales y contraste de compatibilidad con los cálculos de combate.

**Pendiente:** presupuestos numéricos por relación, curvas especializadas finales, simulaciones de daño/defensa/tiempos de encuentro y aprobación de balance. No se ha cambiado código de producción ni se ha alterado la curva ofensiva v1.0.
