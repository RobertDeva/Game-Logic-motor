# Simulación y recalibración del combate — Mythical Exodus

**Estado:** simulación determinista revisada con el presupuesto secundario combinado y las fórmulas del dominio v1.0. Sustituye los resultados de la simulación anterior.  
**Fecha:** 2026-12-03  
**Documento rector:** [combat-damage-and-enemy-scaling.md](combat-damage-and-enemy-scaling.md)

## 1. Decisiones normativas usadas

- Daño físico máximo del arma a +10, antes de escalado: **400**.
- Suma de todos los canales secundarios del arma a +10, antes de escalado: **300**.
- Presupuesto base total máximo: **700**.
- Ningún golpe normal puede superar **2.500 de daño total agregado por impacto** después de mitigaciones.
- La suma de coeficientes de escalado directo de cada componente no supera +75 %.
- Voluntad aporta hasta +15 % de daño universal, aplicado una sola vez por componente.
- Las letras S, A, B, C, D y E conservan los coeficientes calibrados para Mythical Exodus: 55 %, 40 %, 27,5 %, 17,5 %, 10 % y 5 %.

Los 300 puntos secundarios son un presupuesto conjunto. Una espada que tenga fuego, hielo y electricidad debe repartir los 300 puntos entre esos tres componentes; no puede asignar 300 a cada uno.

## 2. Auditoría del modelo matemático y del código

La simulación revisada utiliza el comportamiento del dominio v1.0:

### 2.1 Cálculo ofensivo

Para cada componente:

\[
P_k=B_k\cdot U(n)\cdot\left(1+\sum_i C_{k,i}G_i(A_i)\right)\cdot M_{mov}\cdot M_{habilidad}\cdot M_{condición}\cdot M_{Vol}
\]

\[
M_{Vol}=1+0.15\cdot G_{Voluntad}(Voluntad)
\]

La suma de coeficientes directos por componente no supera 0,75. Voluntad se aplica separadamente, no se añade a esa suma.

### 2.2 Cálculo defensivo

\[
D_{plano,k}=\max(0,P_k-DEF_k)
\]

\[
R_k=clamp(R_{estadística,k}+R_{equipo,k}+R_{estado,k},R_{min,k},R_{max,k})
\]

\[
D_{final,k}=D_{plano,k}\cdot(1-R_k)\cdot M_{vulnerabilidad,k}
\]

El total del impacto es la suma de todos los componentes. El límite de 2.500 se aplica una sola vez al total postmitigación si el impacto es un golpe normal.

**Corrección frente a la simulación anterior:** el código y el modelo matemático v1.0 utilizan defensa plana restada por componente y resistencia porcentual; no utilizan (100/(100+DEF)). La simulación anterior también omitía el multiplicador universal de Voluntad. Los resultados anteriores quedan reemplazados.

## 3. Curvas y coeficientes usados

Los coeficientes alfabéticos son:

| Letra | Coeficiente máximo a atributo 99 |
|---|---:|
| S | +55 % |
| A | +40 % |
| B | +27,5 % |
| C | +17,5 % |
| D | +10 % |
| E | +5 % |
| — | 0 % |

Las curvas utilizadas son las curvas versionadas reales de `AttributeScalingCurveSet.Version1`, no la tabla de interpolación simplificada de la simulación anterior. En los perfiles de techo de esta batería, los atributos relevantes y Voluntad están en 99, por lo que sus curvas normalizadas valen 1. La progresión a 30 y 60 se muestra aparte para el arma media.

## 4. Arquetipos de armas recalculados

Los perfiles son arquetipos de referencia, no un catálogo final. El daño base está expresado a +10, antes de escalado.

| Arquetipo | Daño base | Escalado | APS | Multiplicador del golpe | Daño de Postura |
|---|---:|---|---:|---:|---:|
| Rápida | 220 físico | S | 1,50 | 0,80× | 13 |
| Media | 300 físico | B + C | 0,90 | 1,00× | 20 |
| Pesada | 400 físico | S | 0,55 | 1,00× | 35 |
| Híbrida | 200 físico + 150 fuego | B físico + A fuego | 0,95 | 1,00× | 22 |

La híbrida usa 150 de los 300 puntos secundarios disponibles. Su diseño conserva margen para futuras variantes, pero no se le conceden canales gratuitos.

## 5. Enemigos de prueba

| Categoría | PV por barra | Barras | Postura | Defensa plana por canal | Resistencia total | Resistencia postural | Disponibilidad efectiva |
|---|---:|---:|---:|---:|---:|---:|---:|
| Común | 2.500 | 1 | 140 | 20 | 5 % | 100 % | 70 % |
| Resistente | 6.000 | 1 | 230 | 50 | 10 % | 90 % | 62 % |
| Élite | 11.000 | 1 | 320 | 70 | 15 % | 80 % | 56 % |
| Mini-jefe | 16.000 | 1 | 450 | 80 | 20 % | 70 % | 50 % |
| Jefe | 20.000 | 3 | 550 | 100 | 20 % | 65 % | 45 % |

La disponibilidad efectiva representa la fracción del tiempo total durante la que el jugador puede conectar ataques útiles. El resto contempla anticipación, esquivas, desplazamientos, recuperación enemiga y transiciones. Es un supuesto de simulación, no una estadística permanente del motor.

Para esta batería se asignó el mismo valor de defensa plana y resistencia a todos los tipos de daño del enemigo de referencia. Esto permite aislar el efecto de dividir el presupuesto entre canales; los encuentros reales deben tener perfiles defensivos específicos por tipo.

## 6. Daño por impacto y DPS activo contra el jefe

Se usan atributos relevantes en 99 y Voluntad 99. El jefe tiene defensa plana 100 y resistencia 20 %.

| Arquetipo | Daño por impacto | APS | DPS activo |
|---|---:|---:|---:|
| Rápida | 171,0 | 1,50 | 256,5 |
| Media | 320,2 | 0,90 | 288,2 |
| Pesada | 490,4 | 0,55 | 269,7 |
| Híbrida | 267,8 | 0,95 | 254,4 |

La diferencia de DPS activo sigue siendo moderada. La pesada mantiene menor frecuencia, pero golpea más fuerte y genera más presión de Postura. La híbrida conserva flexibilidad de daño a cambio de un DPS menor que los perfiles especializados.

## 7. Tiempos de combate recalculados

Se compara el número de impactos para agotar la Vitalidad de una barra con el número de impactos para romper Postura. Se usa el primero de ambos eventos como condición de derrota de la barra: si se rompe Postura antes, se ejecuta; si se agota la Vitalidad antes, muere por daño.

\[
P_{neto/golpe}=P_{arma}\cdot R_{postura}-\frac{0.005\cdot P_{enemigo}}{APS}
\]

\[
T=\frac{impactos\ efectivos}{APS\cdot disponibilidad}
\]

| Enemigo | Rápida | Media | Pesada | Híbrida | Objetivo |
|---|---:|---:|---:|---:|---:|
| Común | 8,6 s | 9,5 s | 10,4 s | 9,0 s | 5–15 s |
| Resistente | 23,7 s | 25,1 s | 23,5 s | 22,1 s | 15–35 s |
| Élite | 41,7 s | 45,6 s | 42,2 s | 39,5 s | 25–60 s |
| Mini-jefe | 80,0 s | 88,9 s | 83,6 s | 73,7 s | 60–180 s |
| Jefe, 3 × 20.000 PV | 6:13 | 6:55 | 6:16 | 5:44 | 3–7 min |

Todos los perfiles quedan dentro de los objetivos de duración. Los enemigos comunes son derrotados principalmente por daño de Vitalidad antes de romper Postura. En resistentes, élites, mini-jefes y jefes, la ruptura de Postura llega antes que el agotamiento directo de la barra en estos perfiles.

### 7.1 Impactos estimados para romper la Postura del jefe

| Arquetipo | Impactos por ruptura |
|---|---:|
| Rápida | 84 |
| Media | 56 |
| Pesada | 31 |
| Híbrida | 49 |

La Postura se reinicia tras cada ejecución de la barra del jefe. La diferencia mantiene identidades distintas: rápida por frecuencia, pesada por presión por golpe e híbrida por versatilidad.

## 8. Progresión del arma media con curvas v1.0

El arma media usa 300 físico con coeficientes B y C asignados a Fuerza y Destreza (0,275 y 0,175). Voluntad recibe su multiplicador separado. Contra el jefe de referencia:

| Fuerza/Destreza/Voluntad | Bonificación directa B+C | Multiplicador de Voluntad | Daño por impacto |
|---:|---:|---:|---:|
| 30 | +14,19 % | 1,04275× | 205,8 |
| 60 | +32,76 % | 1,10053× | 270,7 |
| 99 | +45,00 % | 1,15000× | 320,2 |

La tabla supone los mismos valores para Fuerza, Destreza y Voluntad. La curva v1.0 produce valores distintos a la tabla simplificada de la simulación anterior; por eso esta progresión sustituye los valores previos.

## 9. Auditoría de armas con varios daños secundarios

Se prueba un arma de techo con 400 físico y 300 puntos secundarios combinados. El presupuesto secundario se reparte equitativamente entre 1 y 7 tipos. Cada componente usa el máximo de escalado directo permitido (+75 %) y Voluntad 99 (+15 %). El objetivo de prueba tiene defensa plana 100 y resistencia 20 % en todos los tipos.

| Número de canales secundarios | Base por canal secundario | Daño agregado por impacto |
|---:|---:|---:|
| 1 | 300 | 967 |
| 2 | 150 | 887 |
| 3 | 100 | 807 |
| 4 | 75 | 727 |
| 5 | 60 | 647 |
| 6 | 50 | 567 |
| 7 | 42,86 | 564 |

El daño agregado no aumenta al añadir canales. Con defensa plana cero y la misma resistencia del 20 %, todas las distribuciones producen el mismo daño agregado: **1.127**. La diferencia aparece cuando la defensa plana se resta por separado de cada componente.

Con defensa plana 100, al repartir el presupuesto entre seis o siete canales, cada componente secundario queda casi totalmente absorbido por la defensa plana. En siete canales, los secundarios no superan la defensa y el impacto queda reducido al componente físico.

**Conclusión de balance:** más tipos de daño aportan cobertura y permiten explotar debilidades distintas, pero no deben interpretarse como una bonificación directa de daño. El modelo actual penaliza la fragmentación contra enemigos que tengan defensa plana elevada en todos los tipos. No se recomienda subir el presupuesto secundario; primero deben diseñarse perfiles de defensa por tipo y probar combinaciones desiguales. Si en juego se desea que un arma de muchos elementos siga siendo eficaz contra defensas uniformes, habrá que revisar la curva de defensa plana o su granularidad, no duplicar los 300 puntos.

## 10. Prueba del límite de 2.500

Con el máximo base de 400 físico + 300 secundarios combinados, escalado directo máximo de +75 % en cada componente, Voluntad 99 y multiplicador situacional 2,25×:

\[
(400+300)\cdot1.75\cdot1.15\cdot2.25=3169.69
\]

En un objetivo sin defensa ni resistencia, el impacto normal se limita a **2.500**. El límite se aplica después de sumar todos los componentes y no se reinicia por canal.

Con el mismo equipo frente al jefe de referencia, las defensas reducen el resultado por debajo del techo en la distribución de prueba. Por tanto, el límite protege las combinaciones extremas, pero no sustituye el balance de las defensas y los presupuestos de daño.

## 11. Hallazgos y riesgos

### 11.1 Presupuesto secundario

La regla de 300 compartidos elimina la posibilidad de que cada elemento añada otros 300 puntos. Es una restricción clara y fácil de verificar en datos de armas, pero todavía no está aplicada por el código.

### 11.2 Defensa plana por componente

La defensa plana puede castigar repetidamente un arma que reparte un presupuesto fijo entre muchos componentes. Los perfiles de enemigo deben tener defensas específicas por tipo; no conviene asignar automáticamente la misma defensa alta a todos los elementos.

### 11.3 Armas híbridas

La híbrida reajustada de 200 físico + 150 fuego alcanza 254,4 DPS activo en el jefe de referencia, cerca de la rápida (256,5) y la pesada (269,7), sin superar a la media (288,2). Su mayor cobertura elemental compensa su menor daño físico; se conserva como arquetipo recomendado, no como regla obligatoria.

### 11.4 Supervivencia del jugador

La supervivencia completa aún no está certificada porque falta fijar la Vitalidad máxima definitiva y ejecutar patrones reales. Se establece un presupuesto enemigo por porcentaje de Vitalidad máxima recibida; debe validarse con cadenas, proyectiles, defensas y ventanas reales.

### 11.5 Estados alterados, Artes y ejecuciones

Veneno, sangrado y congelamiento tienen ahora umbrales, acumulación, duración y presupuestos por activación definidos en la especificación rectora. Artes y Muertebendita quedan fuera del límite de 2.500 de los golpes normales y utilizan presupuestos independientes, sin obligación de respetar ese techo.

## 12. Auditoría del código actual

La revisión de `OffensiveDamageCalculator`, `DefensiveDamageCalculator` y `CombatResourceImpactApplier` encuentra:

- El dominio ya permite varios componentes de daño por ataque y los calcula de forma independiente.
- El cálculo ofensivo limita los coeficientes directos por componente a 0,75 y aplica Voluntad hasta 1,15×.
- No existe una validación de contenido que garantice 400 físico y 300 secundarios combinados por arma.
- La defensa implementada es resta plana por componente, seguida de resistencia porcentual y vulnerabilidad. No es la fórmula (100/(100+DEF)) que aparecía en el documento anterior.
- El máximo ordinario de resistencia del 60 % es una política de contenido, pero el perfil técnico permite configurar límites superiores.
- El tope de 2.500 no está implementado en los tres componentes revisados. `CombatResourceImpactApplier` recibe daño ya resuelto y no conoce si procede de un golpe normal, Arte o estado. El tope debe aplicarse en el resolvedor final del impacto, después de sumar los componentes postmitigación y antes de crear `CombatResourceImpact`.
- La mejora +0 a +10 no se aplica dentro de `OffensiveDamageCalculator`; el contenido debe entregar la potencia base ajustada una sola vez.

Estas brechas deben convertirse en validaciones y pruebas automatizadas. La arquitectura soporta componentes múltiples, pero todavía no garantiza los límites normativos del arma ni el techo del golpe normal.

## 13. Próxima batería de validación

Antes de declarar cerrado el balance:

1. Probar las distribuciones iniciales reales de todas las clases.
2. Probar personajes de nivel medio y avanzado con atributos 30, 60 y 99.
3. Probar armas +0, +5 y +10.
4. Probar escalados S, A, B, C, D y E, simples y múltiples.
5. Probar armas con 1–7 canales secundarios y distribuciones no uniformes.
6. Probar defensas físicas y elementales desiguales: 0, 25, 50, 100, 150 y 200.
7. Probar resistencias/absorciones de 0 %, 20 %, 40 % y 60 %.
8. Probar ventajas, desventajas, críticos, puntos débiles y el límite situacional 2,25×.
9. Probar jefes de 3, 4 y 5 barras y ventanas de ataque distintas.
10. Cerrar la Vitalidad máxima y validar el daño enemigo por categoría, incluyendo cadenas completas y ataques excepcionales.
11. Probar umbrales, frecuencia de activación, duración y daño acumulado de veneno, sangrado y congelamiento.
12. Definir presupuestos específicos de Artes y Muertebendita, sin aplicarles el límite de 2.500 de los golpes normales.
13. Automatizar las validaciones 400 físico, 300 secundarios combinados, escalado máximo por componente y 2.500 por impacto normal del jugador.

Registrar daño por componente, daño total antes/después de mitigación, daño recortado por el límite, DPS efectivo, golpes para romper Postura, ejecuciones, tiempo de combate, daño recibido y tiempo de exposición.


## 14. Presupuesto ofensivo de enemigos

Los enemigos no usan armas mejoradas ni la progresión ofensiva de las armas del jugador. Sus ataques tienen valores intrínsecos por criatura y movimiento. No reciben multiplicador +0 a +10, escalado de arma de +75 % ni Voluntad del jugador.

| Ataque enemigo | Daño final esperado por impacto |
|---|---:|
| Común ordinario | 3–5 % de la Vitalidad máxima del jugador |
| Resistente ordinario | 4–6 % |
| Élite ordinario | 5–7 % |
| Mini-jefe ordinario | 6–9 % |
| Jefe ordinario | 5–8 % |
| Jefe fuerte telegrafiado | 9–13 % |
| Jefe excepcional telegrafiado | 14–18 % |

Los porcentajes son postmitigación. Las cadenas se evalúan por daño total. Los enemigos rápidos usan el extremo inferior. El escalado por zona puede aumentar su daño intrínseco dentro de límites propios, pero no simula refuerzos de armas del jugador. El límite de 2.500 no aplica a enemigos.

## 15. Presupuestos de estados alterados

### Reglas comunes
- Umbral base: 100 unidades por estado.
- Decaimiento: tras 2 segundos sin acumulación, pierde 8 unidades/s.
- Tras activarse, el siguiente umbral aumenta 50 % durante 15 segundos y luego retorna al valor base si no se reactiva.
- Dividir un impacto en varios componentes no duplica la acumulación.
- No existen instancias paralelas del mismo estado en un objetivo.
- La acumulación recibida se reduce por la resistencia específica del objetivo.
- Los presupuestos de daño se contabilizan por activación y no se duplican al renovar una instancia.

### Veneno
- Duración: 10 s.
- Daño: 0,5 % de Vitalidad máxima/s, en 10 pulsos.
- Total por activación: 5 % de Vitalidad máxima.
- Jefes/colosos: máximo 2 % de Vitalidad de la barra actual por activación.
- Renovar no crea una segunda instancia simultánea.

### Sangrado
- Estallido inmediato: 3 % de Vitalidad máxima.
- Jefes/colosos: máximo 1,5 % de Vitalidad de la barra actual.
- No tiene daño periódico ni recibe escalado de arma o crítico del impacto que completa el umbral.

### Congelamiento
- Daño directo al activarse: 2 % de Vitalidad máxima en enemigos comunes, resistentes, élites y mini-jefes; 1 % de la barra de Vitalidad actual en jefes/colosos.
- El daño adicional no escala con atributos, arma ni crítico. El impacto que completa el umbral se resuelve antes de aplicar el debilitamiento.
- Reducción de defensa física plana: 10 % en enemigos comunes, resistentes, élites y mini-jefes; 5 % en jefes/colosos.
- Reducción de absorción física: 5 puntos porcentuales en enemigos comunes, resistentes, élites y mini-jefes; 3 puntos porcentuales en jefes/colosos. Nunca reduce la absorción por debajo de 0 %.
- Duración del debilitamiento: 8 s en enemigos comunes, resistentes, élites y mini-jefes; 5 s en jefes/colosos.
- Solo afecta defensa y absorción físicas; no debilita defensas elementales.
- Control: común 2,0 s; resistente 1,5 s; élite 1,0 s; mini-jefe 0,75 s.
- Jefes/colosos: interrupción de 0,4 s, nunca inmovilización completa.
- Después, 15 s de resistencia al control por congelación.
- Una nueva activación renueva una sola instancia; no acumula reducciones ni daño paralelo.

Los valores son un baseline de prototipo. La frecuencia y el daño acumulado se comparan en ventanas de 30, 60 y 120 segundos en el informe consolidado de validación.

## 16. Alcance del límite de 2.500

El techo de 2.500 se aplica exclusivamente al daño total agregado de un golpe normal del jugador, después de resolver todos sus canales y mitigaciones. No se aplica a Artes de combate, Muertebendita, daño periódico de estados ni ataques de enemigos. Estas categorías tienen presupuestos propios y no son ilimitadas: se equilibran por coste, frecuencia, duración, riesgo y daño acumulado.


## 17. Referencia de validación consolidada

La batería de comparación de armas, las pruebas de Vitalidad/Postura, la frecuencia determinista de estados, el presupuesto de daño enemigo y el dictamen de calibración se encuentran en [combat-system-validation-report.md](combat-system-validation-report.md). Los resultados son simulaciones matemáticas de referencia y no sustituyen pruebas jugables.


## 18. Corrección de la relación Vitalidad/Postura

La condición de derrota de una barra sigue siendo la primera que se alcance (Vitalidad agotada o Postura rota), pero los ataques directos que dañan Vitalidad también ejercen presión de Postura en ese mismo impacto. Por tanto, las dos magnitudes no son independientes en la aplicación del ataque: avanzan simultáneamente con valores separados. La presión no se deriva 1:1 del daño a Vitalidad; se calcula con el parámetro de Postura del movimiento y su propia mitigación. Las acciones de presión pura pueden afectar Postura sin daño a Vitalidad. La simulación anterior de impactos para romper Postura debe interpretarse como presión acumulada de los impactos directos, no como una ruta que excluye el daño a Vitalidad.
