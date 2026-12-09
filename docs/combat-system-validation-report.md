# Informe de validación y recalibración del combate — Mythical Exodus

**Fecha:** 2026-12-03  
**Estado:** baseline técnico consolidado y documentado; calibración matemática de referencia ejecutada. Los resultados son simulaciones deterministas de dominio, no pruebas de animación, IA, hitboxes ni playtesting.  
**Documentos relacionados:** [escala de combate](combat-damage-and-enemy-scaling.md), [simulación de balance](combat-balance-simulation.md), [modelo matemático](combat-mathematical-model.md).

## 1. Dictamen ejecutivo

El sistema tiene una estructura coherente: daño por componentes, defensa plana por canal, resistencia porcentual, afinidades, Postura, ejecución y estados alterados trabajan como subsistemas diferenciados. Los cuatro arquetipos de referencia permanecen dentro de los tiempos objetivo ya establecidos. No se aumenta el presupuesto de daño de armas ni la Vitalidad de enemigos para corregir diferencias de DPS.

Se fijan para el baseline de prototipo:
- conservar los presupuestos de armas: 400 físico + 300 secundarios combinados a +10;
- conservar el escalado directo máximo de +75 % por componente, Voluntad hasta +15 % y el límite de 2.500 solo para golpes normales del jugador;
- conservar los perfiles de armas y sus objetivos de duración existentes;
- mantener la separación de Postura y Vitalidad y tratar la ruptura de Postura como una ruta de derrota real;
- cerrar los parámetros de referencia de congelamiento descritos en la sección 5;
- mantener veneno y sangrado con presupuestos separados, pero someter su frecuencia a límites de activación y a las pruebas de encuentro;
- fijar presupuestos de daño recibido enemigo como porcentajes de la Vitalidad máxima del jugador, siempre después de mitigación.

No se declara el balance final del juego cerrado: faltan datos definitivos de Vitalidad del jugador, catálogo completo de movimientos, temporización de animaciones y pruebas dentro de una ejecución jugable. Este informe sí resuelve la calibración matemática disponible ahora y deja criterios verificables para implementarla.

## 2. Reglas que no deben alterarse durante la calibración

| Regla | Baseline |
|---|---:|
| Daño físico base máximo de arma +10 | 400 |
| Suma de daño secundario base +10 | 300 compartidos |
| Escalado directo máximo por componente | +75 % |
| Multiplicador máximo de Voluntad | 1,15× |
| Producto máximo de modificadores situacionales normales | 2,25× |
| Tope de golpe normal del jugador | 2.500, agregado postmitigación |
| Absorción/resistencia ordinaria máxima | 60 % |
| Ventaja / desventaja / reciprocidad | 1,50× / 0,75× / 1,25× |

Artes de combate, Muertebendita, daño periódico de estados y ataques enemigos no usan el tope de 2.500. Esto no los hace ilimitados: cada categoría conserva su propio presupuesto.

Los enemigos no utilizan refuerzos +0 a +10, presupuestos de arma del jugador, escalado de atributos de arma ni Voluntad del jugador. Su daño procede de perfiles intrínsecos por criatura y movimiento.

## 3. Prueba comparativa de armas

Se conservan los arquetipos de referencia ya recalculados contra el jefe de prueba:

| Arquetipo | Daño por impacto | APS | DPS activo | Tiempo contra jefe de 3 × 20.000 PV |
|---|---:|---:|---:|---:|
| Rápida | 171,0 | 1,50 | 256,5 | 6:13 |
| Media | 320,2 | 0,90 | 288,2 | 6:55 |
| Pesada | 490,4 | 0,55 | 269,7 | 6:16 |
| Híbrida | 267,8 | 0,95 | 254,4 | 5:44 |

Los tiempos se mantienen dentro del objetivo de 3–7 minutos. La diferencia de DPS activo no basta por sí sola para declarar una familia superior: la rápida favorece presión y acumulación, la media es estable, la pesada concentra daño y Postura por apertura, y la híbrida ofrece cobertura de tipos.

**Criterio de balance:** no igualar todas las armas por DPS exacto. Mantener una banda razonable de rendimiento sostenido y compensar mediante alcance, recuperación, presión de Postura, seguridad de la ventana, consumo de energía y cobertura de afinidades. No se aumentará el daño de la híbrida solo para superar a la media.

## 4. Vitalidad frente a Postura

La Vitalidad y la Postura son magnitudes distintas, con capacidades, defensas, recuperación y consecuencias propias. Sin embargo, durante el combate, cada daño directo efectivo a Vitalidad que no sea consecuencia de una ejecución se refleja también en Postura mediante una correspondencia porcentual: el porcentaje de Vitalidad máxima perdido se aplica como el mismo porcentaje de Postura máxima reducida. Por ejemplo, perder un 5 % de la Vitalidad máxima por daño directo reduce un 5 % de la Postura máxima. Los puntos absolutos de ambas magnitudes no son equivalentes.

Por eso, un mismo impacto directo puede avanzar simultáneamente ambas condiciones de derrota. La simulación de referencia derrota enemigos comunes principalmente agotando Vitalidad; en resistentes, élites, mini-jefes y jefes, la ruptura de Postura puede llegar antes. Esta diferencia de resultados se conserva sin confundir las unidades de ambas barras.

Reglas de validación:
1. Todo daño directo efectivo a Vitalidad durante el combate genera una reducción de Postura equivalente al mismo porcentaje de sus respectivos máximos, excepto el daño a Vitalidad consecuencia de una ejecución.
2. La conversión utiliza el daño efectivo aplicado a Vitalidad respecto a la Vitalidad máxima total del objetivo; el resultado se aplica como porcentaje de la Postura máxima.
3. Daño periódico, ambiental o pasivo no activa automáticamente esta conversión.
4. Una acción puede ejercer presión de Postura independiente sin dañar Vitalidad (por ejemplo, desestabilización o presión sobre un bloqueo, si así se define); esa contribución no debe duplicar la presión derivada del daño directo.
4. Un enemigo común debe poder caer por daño directo sin exigir una ejecución.
5. Los enemigos resistentes deben ofrecer una ruta de ejecución viable, pero no necesariamente más rápida para toda arma.
6. La Postura debe recuperarse cuando el enemigo deja de estar bajo presión; su recuperación disminuye al bajar su Vitalidad.
7. Los jefes conservan sus barras, transiciones y reglas de Muertebendita. No se debe duplicar la duración del encuentro elevando a la vez Vitalidad y Postura.

Los impactos estimados para romper la Postura del jefe de referencia son: rápida 84, media 56, pesada 31 e híbrida 49. La pesada destaca por impacto; la rápida necesita continuidad. Es una diferencia intencional, no una anomalía que deba borrarse.

## 5. Congelamiento: especificación consolidada

El congelamiento es un estado de **control y vulnerabilidad física**, no solo una interrupción. Al activarse produce daño directo moderado a Vitalidad y debilita temporalmente las defensas físicas.

| Parámetro | Comunes/resistentes/élites/minijefes | Jefes y colosos |
|---|---:|---:|
| Daño directo al activarse | 2 % de Vitalidad máxima | 1 % de la barra de Vitalidad actual |
| Reducción de defensa física plana | 10 % | 5 % |
| Reducción de absorción física | 5 puntos porcentuales | 3 puntos porcentuales |
| Duración del debilitamiento | 8 s | 5 s |
| Control | común 2 s; resistente 1,5 s; élite 1 s; mini-jefe 0,75 s | interrupción/reacción 0,4 s; nunca inmovilización completa |

Reglas de aplicación:
- El daño adicional de congelamiento se aplica una sola vez al alcanzar el umbral; no escala con atributos, arma ni crítico.
- El impacto que completa el umbral se resuelve con las defensas que el objetivo tenía antes de congelarse. El debilitamiento afecta a impactos posteriores.
- La reducción de defensa física se aplica a la defensa plana física efectiva, no a todas las defensas.
- La reducción de absorción se resta en puntos porcentuales y no puede llevar la absorción por debajo de 0 %.
- No reduce defensas ni absorciones elementales.
- No se acumulan varias reducciones: una nueva activación renueva la duración de una sola instancia.
- La resistencia de 15 s al control por congelación se mantiene. No concede inmunidad al daño adicional ni al debilitamiento si el estado vuelve a activarse.
- No interrumpe ataques de jefe después de su punto de compromiso, salvo regla específica del encuentro.

Ejemplo de impacto físico contra un jefe: potencia 300, defensa 100 y absorción 20 %. Antes del congelamiento: (300 − 100) × 0,80 = 160. Durante el debilitamiento: (300 − 95) × 0,83 = 170,15. La mejora del impacto posterior es aproximadamente 6,34 %. Con potencia 1.000, la mejora es aproximadamente 3,75 %. El beneficio es táctico y depende del perfil defensivo; no es un multiplicador universal fijo.

## 6. Prueba de frecuencia de estados

Se ejecutó un modelo determinista de impactos sostenidos, con umbral 100, umbral posterior 150 durante 15 s, decaimiento de 8 unidades/s tras 2 s sin impactos y sin instancias paralelas. Acumulación de referencia por impacto: rápida 9, media 12, pesada 17 e híbrida 12 unidades. Las cadencias son las de los arquetipos de la sección 3. Se supone que todos los impactos conectan; por tanto, es un techo teórico de frecuencia, no una predicción de combate real.

| Arquetipo | Activaciones en 30 s | En 60 s | En 120 s |
|---|---:|---:|---:|
| Rápida | 2 | 5 | 10 |
| Media | 2 | 4 | 8 |
| Pesada | 2 | 4 | 7 |
| Híbrida | 2 | 4 | 9 |

Las primeras activaciones ocurren aproximadamente a los 8,0 s (rápida), 10,0 s (media), 10,9 s (pesada) y 9,5 s (híbrida). La rápida activa más veces por su cadencia; la pesada no queda automáticamente excluida, porque aporta más acumulación por impacto.

**Lectura de balance:** los presupuestos de daño por activación no pueden evaluarse aislados de esta frecuencia. En 60 s sostenidos, el veneno de 5 % por activación puede acumular hasta 25 % de la Vitalidad máxima contra un objetivo ordinario con arma rápida; el sangrado de 3 % puede llegar a 15 %. Contra jefes, los límites actuales por barra reducen esa presión: veneno 2 % y sangrado 1,5 % por activación. Estos máximos requieren impactos continuos y no incluyen ventanas defensivas, desplazamientos ni resistencia a acumulación.

Se conserva el presupuesto actual como baseline, con estas salvaguardas obligatorias: un solo efecto activo por tipo, umbral creciente, resistencia de acumulación configurable por categoría, y registro de daño de estado separado. Si la frecuencia real en combate supera la simulación de exposición prevista, se ajustará primero la acumulación recibida o el umbral, no se crearán inmunidades arbitrarias.

## 7. Daño enemigo y supervivencia

El daño enemigo se mide como porcentaje de la Vitalidad máxima del jugador **después** de sus defensas y absorciones:

| Ataque | Daño final por impacto |
|---|---:|
| Común ordinario | 3–5 % |
| Resistente ordinario | 4–6 % |
| Élite ordinario | 5–7 % |
| Mini-jefe ordinario | 6–9 % |
| Jefe ordinario | 5–8 % |
| Jefe fuerte telegrafiado | 9–13 % |
| Jefe excepcional telegrafiado | 14–18 % |

Presupuesto de secuencias:
- Una cadena ordinaria de tres impactos de jefe debe representar normalmente 15–24 % de la Vitalidad máxima.
- Una secuencia de tres impactos fuertes de élite debe quedar normalmente en 15–21 %.
- Un ataque excepcional de jefe puede alcanzar 18 %, pero no debe combinar simultáneamente seguimiento perfecto, área amplia, alta velocidad y recuperación mínima.
- Como criterio de lectura, una secuencia de error ordinaria no debe quitar más de aproximadamente 30 % de la Vitalidad máxima en una ventana corta, salvo mecánica excepcional claramente anunciada.
- Los ataques rápidos se sitúan en el extremo inferior; ataques lentos, comprometidos y legibles pueden acercarse al extremo superior.
- El bloqueo, desvío, esquiva, armadura y resistencia deben resolver el daño por el pipeline común. Los porcentajes no ignoran defensas.

La supervivencia no puede certificarse todavía en puntos absolutos porque la Vitalidad máxima final y el catálogo de movimientos no están cerrados. El presupuesto porcentual permite probarla sin inventar esa cifra. Antes de aprobar un encuentro se registrarán daño recibido por cadena, tiempo entre ataques, oportunidades de respuesta, cargas curativas consumidas y margen de recuperación.

## 8. Afinidades, defensas y límites extremos

La prueba multicanal existente demuestra que repartir 300 puntos secundarios entre más canales no crea daño base adicional. La defensa plana por componente puede penalizar la fragmentación si un enemigo tiene defensa elevada en todos los canales. Por ello:
- los perfiles de enemigo deben declarar defensas y resistencias por tipo;
- no se asignará automáticamente la misma defensa plana elevada a todos los elementos;
- no se aumentará el presupuesto secundario para compensar una configuración defensiva mal diseñada;
- una vulnerabilidad elemental no se aplicará dos veces como afinidad y como modificador adicional;
- la absorción ordinaria no superará 60 %;
- el límite 2.500 se aplica una sola vez al total postmitigación del golpe normal, nunca por canal.

Prueba extrema de referencia: (400 + 300) × 1,75 × 1,15 × 2,25 = 3.169,69 antes de mitigación. El límite normal recorta el total a 2.500 en un objetivo sin defensa. Artes y Muertebendita quedan fuera de ese techo, pero deben tener presupuestos propios según coste, preparación, riesgo, duración y frecuencia.

## 9. Reglas de decisión para futuras iteraciones

No se corrige una diferencia de rendimiento inflando PV de enemigos. El orden de ajuste será:
1. verificar errores de fórmula, doble aplicación de modificadores y límites;
2. revisar ventana real de conexión, recuperación y alcance;
3. revisar presión de Postura y oportunidades de ejecución;
4. revisar defensas específicas por tipo y mitigación de Postura;
5. revisar acumulación/umbral de estados;
6. revisar daño por impacto y solo al final la Vitalidad del enemigo.

Toda simulación debe guardar versión de parámetros, distribución de atributos, mejora del arma, enemigo, defensa, resistencia, disponibilidad de ataque, duración, DPS, presión de Postura, estados activados y daño recibido. No comparar resultados de modelos distintos como si fueran la misma batería.

## 10. Alcance y limitaciones de esta validación

Esta batería es matemática y determinista. No simula IA, animaciones, colisiones, seguimiento, cancelaciones, lectura humana, latencia ni decisiones del jugador. Los porcentajes de exposición y las cadencias sostenidas son supuestos explícitos. El sistema queda **documentado y calibrado como baseline de prototipo**, no certificado como balance final de producción. La siguiente validación real deberá ejecutar estos escenarios en el motor y comparar los registros con los objetivos de este documento.
