# Simulación y calibración del combate — Mythical Exodus

**Estado:** primera batería de simulaciones deterministas y calibración recomendada.  
**Fecha:** 2026-12-03  
**Documento rector relacionado:** [combat-damage-and-enemy-scaling.md](combat-damage-and-enemy-scaling.md)

## 1. Resultado ejecutivo

Se simularon cuatro arquetipos de arma contra cinco categorías de enemigos, incluyendo enemigos con varias decenas de miles de PV y un jefe de tres barras. El modelo incorpora:

- Mejora de arma +0 a +10.
- Escalado alfabético S–E.
- Curva de atributos de 0 a 99.
- Presupuesto compartido de escalado de +75 % por canal.
- Daño físico y elemental calculados por separado.
- Defensa plana y absorción porcentual.
- Cadencia de ataques.
- Daño de Postura, recuperación bajo presión y resistencia postural del enemigo.
- Ventanas efectivas de ataque y ejecución por ruptura de Postura.
- Límite absoluto de 2.500 de daño total por golpe normal.

**Resultado:** con los parámetros calibrados aquí, los tiempos de combate quedan dentro de los objetivos de diseño: enemigos comunes 11–13 s, resistentes 22–25 s, élites 39–46 s, mini-jefes 74–89 s y jefe de tres barras 5:44–6:55.

La calibración es adecuada como primera versión de balance. No sustituye las pruebas de juego con animaciones, IA, hitboxes y telemetría real.

## 2. Parámetros de escalado usados

### 2.1 Coeficientes alfabéticos

| Rango | Contribución máxima a atributo 99 |
|---|---:|
| S | +55 % |
| A | +40 % |
| B | +27,5 % |
| C | +17,5 % |
| D | +10 % |
| E | +5 % |
| — | 0 % |

Cada contribución se multiplica por la curva normalizada del atributo. Las contribuciones se suman y comparten un límite de +75 % por canal.

### 2.2 Curva de atributo

Se utilizó interpolación lineal entre estos puntos:

| Atributo | Factor |
|---:|---:|
| 0 | 0 % |
| 10 | 12 % |
| 20 | 25 % |
| 30 | 40 % |
| 40 | 52 % |
| 50 | 63 % |
| 60 | 73 % |
| 70 | 82 % |
| 80 | 90 % |
| 90 | 96 % |
| 99 | 100 % |

La curva permite una progresión perceptible desde valores bajos y reduce la ganancia marginal en la parte alta.

### 2.3 Mejora del arma

Se mantiene:

\[
U(n)=0.60+0.04n
\]

El daño y el escalado crecen sobre la misma base mejorada. No se aplica una segunda bonificación de mejora al escalado.

## 3. Arquetipos de arma simulados

Son perfiles de referencia para balance, no todavía estadísticas definitivas de todas las armas del catálogo. Los valores de daño son los máximos de diseño a +10 antes de escalado.

| Arquetipo | Daño base a +10 | Escalado probado | Cadencia | Multiplicador de golpe | Daño de Postura por impacto |
|---|---:|---|---:|---:|---:|
| Rápida | 220 físico | S en atributo pertinente | 1,50 APS | 0,80× | 13 |
| Media | 300 físico | B + C | 0,90 APS | 1,00× | 20 |
| Pesada | 400 físico | S en atributo pertinente | 0,55 APS | 1,00× | 35 |
| Híbrida | 200 físico + 100 fuego | B físico + A fuego | 0,95 APS | 1,00× | 22 |

Para comparar el techo de cada arquetipo se utilizaron atributos en 99. La variante híbrida se ajustó a 200 físico + 100 fuego: una distribución inicial de daño más baja que la suma de dos armas especializadas, compensada por versatilidad de canales.

## 4. Enemigos de prueba

| Categoría | PV por barra | Barras | Postura | Defensa por canal | Absorción | Disponibilidad efectiva de ataque |
|---|---:|---:|---:|---:|---:|---:|
| Común | 2.500 | 1 | 140 | 20 | 5 % | 70 % |
| Resistente | 6.000 | 1 | 230 | 50 | 10 % | 62 % |
| Élite | 11.000 | 1 | 320 | 70 | 15 % | 56 % |
| Mini-jefe | 16.000 | 1 | 450 | 80 | 20 % | 50 % |
| Jefe | 20.000 | 3 | 550 | 100 | 20 % | 45 % |

La disponibilidad efectiva representa la proporción del tiempo total en la que el jugador puede conectar ataques útiles. El resto contempla anticipación de ataques, esquivas, desplazamientos, recuperación del enemigo y transiciones. Es un supuesto de simulación, no una estadística permanente del motor.

La resistencia postural aplicada por categoría fue: común 100 %, resistente 90 %, élite 80 %, mini-jefe 70 % y jefe 65 % del daño postural del arma.

## 5. Fórmulas de simulación

Daño por canal:

\[
D_k=D_{base,k}\cdot U(n)\cdot(1+B_k)\cdot M_{golpe}\cdot M_{tipo}\cdot\frac{100}{100+DEF_k}\cdot(1-ABS_k)
\]

Daño total de impacto:

\[
D_{impacto}=\min\left(2500,\sum_kD_k\right)
\]

La regeneración de Postura bajo presión es 0,5 % de la Postura máxima por segundo. Para cada arma:

\[
P_{neto/golpe}=P_{arma}\cdot R_{postura}-\frac{0.005\cdot P_{enemigo}}{APS}
\]

Los golpes necesarios para romper Postura se comparan con los golpes necesarios para agotar la Vitalidad de la barra. Si la Postura llega primero a cero, se ejecuta al enemigo y se consume la barra de Vitalidad correspondiente. Si la Vitalidad llega primero a cero, el enemigo muere sin que sea necesaria la ejecución.

Tiempo de combate estimado:

\[
T=\frac{Golpes\ por\ barra}{APS\cdot disponibilidad}\cdot número\ de\ barras
\]

Esta aproximación supone una cadencia sostenida durante las ventanas disponibles. La implementación real deberá simular las secuencias de ataque y los tiempos de animación individualmente.

## 6. Resultados: daño por impacto y DPS activo

Contra el jefe de referencia (defensa 100, absorción 20 %):

| Arquetipo | Daño normal por golpe | DPS durante ventana activa |
|---|---:|---:|
| Rápida | 109 | 164 |
| Media | 174 | 157 |
| Pesada | 248 | 136 |
| Híbrida | 158 | 150 |

La diferencia de DPS activo entre los perfiles se mantiene moderada. La pesada sacrifica DPS sostenido a cambio de más daño por golpe y mucha más presión de Postura. La rápida obtiene presión por frecuencia. La híbrida queda cerca del rendimiento medio sin superar a las especializadas en su propio terreno.

## 7. Resultados: tiempos de combate

Los tiempos incluyen las barras múltiples del jefe y la disponibilidad efectiva de ataque descrita en la sección 4.

| Enemigo | Rápida | Media | Pesada | Híbrida | Objetivo de diseño |
|---|---:|---:|---:|---:|---:|
| Común | 11 s | 13 s | 13 s | 11 s | 5–15 s |
| Resistente | 24 s | 25 s | 23 s | 22 s | 15–35 s |
| Élite | 42 s | 46 s | 42 s | 39 s | 25–60 s |
| Mini-jefe | 80 s | 89 s | 84 s | 74 s | 60–180 s |
| Jefe, 3 × 20.000 PV | 6:13 | 6:55 | 6:16 | 5:44 | 3–7 min |

Todos los perfiles quedan dentro de sus objetivos. El jefe de tres barras está cerca del extremo superior con el arma media, pero permanece dentro del máximo de siete minutos.

### 7.1 Golpes para romper Postura del jefe

| Arquetipo | Golpes estimados por ruptura |
|---|---:|
| Rápida | 84 |
| Media | 56 |
| Pesada | 31 |
| Híbrida | 49 |

La cantidad de golpes es por barra/fase, porque la Postura se reinicia tras la ejecución. Esta diferencia es intencional: el arma pesada necesita menos impactos para romper Postura, mientras que la rápida mantiene presión por frecuencia.

## 8. Prueba de progresión: mejora y atributos

Se probó el arma media (300 físico, B+C) contra el jefe de referencia. La defensa y absorción reducen el daño, pero no alteran la letra del arma.

| Mejora | Atributos relevantes | Bonificación de escalado | Daño por golpe |
|---:|---:|---:|---:|
| +0 | 30 | +18 % | 85 |
| +0 | 60 | +32,85 % | 96 |
| +0 | 99 | +45 % | 104 |
| +5 | 30 | +18 % | 113 |
| +5 | 60 | +32,85 % | 128 |
| +5 | 99 | +45 % | 139 |
| +10 | 30 | +18 % | 142 |
| +10 | 60 | +32,85 % | 159 |
| +10 | 99 | +45 % | 174 |

La mejora del arma aporta una progresión clara. Invertir en los atributos relevantes también mejora el daño, pero no permite ignorar las defensas del enemigo ni la mecánica de Postura.

## 9. Prueba del límite absoluto de 2.500

Con arma física a 400 y un canal secundario a 300, ambos a +10 y con escalado máximo de +75 %:

\[
D_{antes\ de\ modificadores}=700+525=1225
\]

Si el impacto recibe el máximo situacional de 2,25×:

\[
1225\cdot2.25=2756.25
\]

El daño se limita a **2.500 total**. El límite se aplica después de sumar todos los canales. Así, un arma híbrida no puede eludirlo acumulando daño físico y elemental.

Con solo daño físico máximo y el mismo multiplicador situacional:

\[
700\cdot2.25=1575
\]

Por tanto, el límite no reduce el daño ordinario de las armas físicas especializadas; actúa como protección frente a combinaciones extremas, especialmente híbridas y acumulaciones de modificadores.

## 10. Ajustes de balance recomendados

La simulación respalda estos parámetros para la siguiente versión de la especificación:

1. **Conservar los coeficientes alfabéticos:** S 55 %, A 40 %, B 27,5 %, C 17,5 %, D 10 %, E 5 %.
2. **Conservar el presupuesto máximo compartido de +75 % por canal.** No conceder el presupuesto completo por cada atributo.
3. **Conservar la curva de atributos 0–99** de la sección 2.2 como curva inicial para escalado de armas.
4. **Usar los perfiles de arma de la sección 3 como arquetipos de referencia.** Las armas individuales podrán apartarse de ellos si su alcance, velocidad, utilidad o riesgo lo justifican.
5. **Mantener el perfil híbrido en 200 físico + 100 elemental a +10** como referencia. Si una variante tiene más canales, debe repartir su presupuesto base y no sumar máximos gratuitos.
6. **Usar 550 de Postura como referencia para el jefe estándar de prueba**, dentro del rango ya definido para jefes. Los jefes particulares podrán variar.
7. **Mantener el límite de 2.500 por impacto normal**, aplicado al total de canales después de mitigación.
8. **Mantener el máximo situacional de 2,25×**, sin permitir multiplicadores equivalentes duplicados para la misma ventaja.
9. **No aumentar la Vitalidad del enemigo para compensar armas rápidas.** Ajustar primero Postura, ventanas, patrones y defensas individuales.
10. **No aumentar automáticamente la cadencia de armas pesadas con atributos.** La identidad de cada perfil debe mantenerse.

## 11. Hallazgos y riesgos detectados

### 11.1 Armas híbridas

La primera configuración híbrida probada (250 físico + 150 fuego) produjo un DPS activo superior al resto. Se redujo a 200 físico + 100 fuego y se ajustó su cadencia de referencia a 0,95 APS. El nuevo resultado de 150 DPS queda entre el arma media y la rápida, sin dominar la categoría.

### 11.2 Armas pesadas

El arma pesada tiene el menor DPS activo de la prueba, pero rompe la Postura del jefe en aproximadamente la mitad de impactos que el arma rápida. Esto crea una identidad funcional distinta sin necesidad de inflar el daño por golpe.

### 11.3 Jefes

La duración se mantiene dentro de 3–7 minutos, pero depende de la oportunidad real de atacar. Si una IA obliga al jugador a pasar más tiempo sin poder responder que el 55 % supuesto, habrá que revisar patrones y ventanas antes de tocar el daño del arma.

### 11.4 Supervivencia del jugador

No se ha cerrado una simulación cuantitativa de supervivencia del jugador. La fórmula definitiva de Vitalidad máxima sigue pendiente de reevaluación y aún no hay un catálogo calibrado de daño por ataque enemigo, cadenas, proyectiles y Artes. Inventar esos valores produciría una falsa validación. La siguiente batería debe cruzar el daño enemigo con las curvas definitivas de Vitalidad, defensas y absorciones del jugador.

### 11.5 Estados alterados

Esta batería no valida todavía la acumulación de veneno, sangrado o congelamiento. Se necesita fijar acumulación por impacto, umbrales, resistencia, duración y daño/efecto de cada estado. Estos sistemas deben tener un presupuesto de daño propio para no convertirse en una forma indirecta de superar el límite normal de 2.500.

## 12. Próxima batería de validación

Antes de convertir esta calibración en definitiva, ejecutar:
- Personajes con atributos iniciales reales de cada clase.
- Personajes de nivel medio y avanzado.
- Armas +0, +5 y +10.
- Variantes S, A, B, C, D y E, tanto simples como múltiples.
- Enemigos con ventajas y desventajas de tipo.
- Defensa 0, 100, 200 y 300; absorción 0 %, 20 %, 40 % y 60 %.
- Golpes normales, fuertes, cargados, críticos y a puntos débiles.
- Artes y ejecuciones con presupuestos separados.
- Jefes de 3, 4 y 5 barras, con diferentes ventanas y resistencias posturales.
- Supervivencia del jugador cuando se cierre la Vitalidad máxima y el daño enemigo.

Registrar daño por canal, daño agregado, daño recortado por el límite, DPS efectivo, tiempo de combate, rupturas de Postura, ejecuciones, daño recibido y tiempo de exposición.

## 13. Autoridad de esta calibración

| Elemento | Estado |
|---|---|
| Daño físico máximo de arma +10 sin escalado: 400 | Decisión expresa del jugador |
| Daño secundario máximo por canal a +10 sin escalado: 300 | Decisión expresa del jugador |
| Ningún golpe normal supera 2.500 de daño total | Decisión expresa del jugador |
| Referencia Soulslike y letras S–E | Decisión expresa del jugador |
| Coeficientes S–E | Calibración asignada; validada en esta batería |
| Curva de atributo para escalado | Calibración asignada; validada inicialmente |
| Presupuesto compartido +75 % por canal | Calibración asignada |
| Arquetipos y perfiles de arma | Valores de referencia simulados, no catálogo final |
| Híbrida 200 físico +100 fuego | Ajuste recomendado por simulación |
| Jefe de prueba 3 × 20.000 PV y 550 Postura | Escenario de referencia simulado |
| Supervivencia y daño recibido por el jugador | Pendiente por falta de Vitalidad máxima y catálogo de daño enemigo definitivo |
| Estados alterados | Pendiente de calibración específica |

**Conclusión:** la combinación de escalado alfabético, presupuesto compartido, perfiles de arma y ruptura de Postura produce tiempos de combate coherentes con los objetivos actuales. Se recomienda adoptar esta calibración como baseline de simulación y mantener los parámetros explícitamente pendientes hasta completar la batería de supervivencia, estados y combate real.
