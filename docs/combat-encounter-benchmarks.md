# Mythical Exodus — escala de encuentros y perfiles de combate

**Versión:** 1.0  
**Estado:** especificación de balance cerrada como línea base de diseño; pendiente de validación mediante simulación ejecutable.  
**Alcance:** encuentros desde enemigos normales hasta jefes con decenas de miles de PV, perfiles de ataque, velocidad, alcance, defensa, resistencia y vulnerabilidad.  
**Principio:** jugador y enemigos comparten el mismo pipeline de combate. La progresión de enemigos se configura por arquetipo y zona, sin copiar automáticamente el nivel del jugador.

## 1. Objetivo de balance

El combate debe permitir que un jugador avanzado se enfrente a enemigos con **10.000–70.000 PV** sin convertirlos en simples esponjas de daño. La duración del encuentro debe depender de:

- daño efectivo por oportunidad, no solo del Attack Rating;
- frecuencia y duración de las ventanas ofensivas;
- presión de Postura y posibilidad de Muertebendita;
- respuestas defensivas correctas e incorrectas;
- resistencias, vulnerabilidades y componentes de daño;
- número de barras y transiciones de fase;
- movilidad, alcance y desplazamiento del enemigo.

Los objetivos temporales de este documento son metas de calibración. No son resultados de una simulación ya ejecutada.

## 2. Escala de progresión del jugador usada como referencia

Se utilizan tres bandas funcionales. No sustituyen los niveles ni las distribuciones iniciales de clase.

| Banda de combate | Contexto de referencia | Daño efectivo sostenido objetivo |
|---|---|---:|
| Inicial | primeras zonas y equipo básico | 45–80 DPS |
| Intermedia | personaje desarrollado, armas mejoradas | 65–105 DPS |
| Avanzada | especialización desarrollada y equipo de alta calidad | 90–140 DPS |
| Final | configuración optimizada, dominio y mejoras altas | 120–167 DPS |

**DPS efectivo sostenido** significa daño real a Vitalidad después de defensa, resistencia y vulnerabilidad, promediado sobre el tiempo total del combate. Incluye desplazamientos, defensas y ventanas en las que no se puede atacar. No es el daño de una cadena ideal de golpes.

El valor base de ataque físico de 25 y la Vitalidad base de 500 permanecen intactos. La potencia final de armas, movimientos y Artes debe producir las bandas anteriores mediante sus propios datos y escalados; no se multiplica globalmente el daño del jugador para forzar el resultado.

## 3. Presupuestos de Vitalidad por arquetipo

Los rangos siguientes son presupuestos de contenido. Un enemigo concreto elige un valor dentro de su rango y puede apartarse de él si su mecánica lo justifica.

| Arquetipo | Vitalidad total | Barras | Duración objetivo |
|---|---:|---:|---:|
| Normal ligero | 600–1.200 PV | 1 | 6–18 s |
| Normal estándar | 1.200–2.400 PV | 1 | 12–30 s |
| Normal pesado | 2.400–4.500 PV | 1 | 20–45 s |
| Resistente menor | 6.000–10.000 PV | 2 | 45–90 s |
| Resistente mayor | 10.000–18.000 PV | 2–3 | 75–150 s |
| Especial / élite | 12.000–25.000 PV | 2–3 | 90–180 s |
| Jefe principal | 30.000–50.000 PV | 3–5 | 180–420 s |
| Jefe final | 45.000–70.000 PV | 4–5 | 240–420 s |

La duración se valida contra la banda de progresión prevista para la zona, no contra todas las bandas simultáneamente. Un enemigo de zona temprana no debe convertirse automáticamente en un enemigo de final de juego porque el jugador haya subido de nivel.

### 3.1 Reparto de barras

- Enemigo normal: una barra.
- Enemigo resistente: hasta tres barras, conforme a la regla funcional existente.
- Jefe: de tres a cinco barras/fases.
- Las barras de un mismo enemigo deben ser iguales por defecto. Una fase puede usar una barra distinta solo cuando su diseño y patrón de combate lo justifiquen.
- Perder una barra de jefe es permanente. El cambio de fase conserva el 40 % de la Postura acumulada, no el 40 % de su capacidad.
- El daño excedente no salta barras ni fases. Se conserva la regla de transición explícita ya documentada.

### 3.2 Presupuesto por fase de jefe

Para un jefe de 30.000–50.000 PV:

| Fases | PV por fase orientativos |
|---:|---:|
| 3 | 10.000–16.667 |
| 4 | 7.500–12.500 |
| 5 | 6.000–10.000 |

Para el jefe final de 45.000–70.000 PV:

| Fases | PV por fase orientativos |
|---:|---:|
| 4 | 11.250–17.500 |
| 5 | 9.000–14.000 |

La cantidad total y el número de fases deben elegirse juntos. No se debe aumentar el número de fases y conservar simultáneamente la Vitalidad total máxima si eso empuja el encuentro fuera de los 3–7 minutos.

## 4. Escala de ataques enemigos

El daño de los ataques se expresa como porcentaje de la Vitalidad máxima del jugador de referencia para la zona, **después de las defensas del jugador**. Así se evita que una misma cifra absoluta resulte trivial al principio y letal al final.

| Tipo de impacto | Daño final objetivo |
|---|---:|
| Ataque ligero normal | 6–10 % |
| Ataque normal comprometido | 10–15 % |
| Ataque pesado | 16–23 % |
| Estocada / embestida | 12–20 % |
| Barrido | 10–18 % |
| Proyectil normal | 8–14 % |
| Ataque especial anunciado | 18–28 % |
| Agarre / ataque de castigo | 22–35 % |
| Ataque imbloqueable de jefe | 25–40 % |

Reglas de seguridad:

1. Un ataque ordinario no debe quitar más del 25 % de la Vitalidad de referencia con una sola conexión, salvo que sea un ataque especial claramente anunciado.
2. Un agarre o ataque imbloqueable puede superar ese valor, pero debe tener una respuesta contextual legible y una ventana de reacción suficiente para el nivel de dificultad.
3. Ningún ataque de jefe debe causar muerte inevitable desde Vitalidad completa por una sola conexión, salvo mecánica explícita de ejecución tras una condición previa.
4. Los ataques en cadena se balancean por el daño total de la secuencia, no por cada golpe aislado. Una secuencia normal completa debe permitir sobrevivir a un error y responder; una secuencia especial puede castigar varios errores.
5. Bloqueo, desvío, esquiva, salto y contraataque tienen resultados propios. No se presupone que bloquear sea respuesta válida a todas las categorías.

## 5. Alcance y velocidad

Las distancias se expresan en metros lógicos del mundo. El alcance geométrico final se confirma con el sistema de colisiones del motor de presentación; el dominio recibe una distancia/condición de alcance ya resuelta.

### 5.1 Rangos de alcance

| Perfil | Distancia efectiva | Uso típico |
|---|---:|---|
| Contacto | 0–1,5 m | agarres, mordidas, golpes muy cortos |
| Corto | 1,5–2,5 m | armas ligeras, golpes rápidos |
| Medio | 2,5–4,5 m | espadas, mandobles, barridos |
| Largo | 4,5–7 m | lanzas, guadañas, embestidas |
| Proyectil | 7–20 m | arcos, magia y proyectiles |
| Artillería / zona | 12–30 m | ataques especiales con área y aviso |

El alcance de un ataque incluye su volumen/área de impacto y no equivale necesariamente a la longitud del arma. Los ataques de zona deben indicar radio, forma, altura y reglas de cobertura.

### 5.2 Tiempos de ataque

Se adopta un reloj de combate en segundos, convertido internamente a ticks por el coordinador. Los perfiles iniciales recomendados son:

| Categoría | Anticipación (startup) | Activo | Recuperación |
|---|---:|---:|---:|
| Ligero rápido | 0,25–0,45 s | 0,08–0,18 s | 0,30–0,55 s |
| Normal | 0,40–0,70 s | 0,10–0,22 s | 0,45–0,80 s |
| Pesado | 0,70–1,10 s | 0,15–0,30 s | 0,75–1,20 s |
| Estocada | 0,45–0,85 s | 0,10–0,20 s | 0,55–0,95 s |
| Barrido | 0,60–1,00 s | 0,18–0,35 s | 0,65–1,10 s |
| Agarre | 0,65–1,10 s | 0,15–0,30 s | 0,80–1,40 s |
| Especial de jefe | 0,90–1,60 s | 0,20–0,50 s | 1,00–2,00 s |

Los extremos inferiores se reservan para ataques rápidos de bajo daño o repertorios que mezclan pausas y fintas. Un ataque de gran daño y alcance no debe combinar simultáneamente startup mínimo, área amplia y recuperación mínima.

### 5.3 Velocidad de proyectiles y desplazamiento

| Perfil | Velocidad inicial |
|---|---:|
| Proyectil lento / zona | 6–12 m/s |
| Proyectil estándar | 12–22 m/s |
| Proyectil rápido | 22–35 m/s |
| Enemigo terrestre pesado | 2,0–3,5 m/s |
| Enemigo terrestre estándar | 3,0–5,0 m/s |
| Enemigo ágil | 4,5–7,0 m/s |
| Embestida | 7–12 m/s durante el impulso |

La velocidad de movimiento no se usa como sustituto del tiempo de anticipación. Los proyectiles deben declarar velocidad, aceleración si existe, seguimiento, radio de impacto y duración máxima. Un proyectil con seguimiento fuerte debe ser más lento o tener una ventana de evasión más generosa.

## 6. Postura y presión por arquetipo

Se conservan las reglas funcionales vigentes:

- Postura y Vitalidad son canales independientes.
- Recuperación normal base: 5 % de la Postura máxima por segundo.
- Recuperación bajo presión base: 0,5 % de la Postura máxima por segundo.
- La recuperación bajo presión no recibe bonificaciones de recuperación normal.
- Enemigos recuperan Postura cuando dejan de recibir presión; su recuperación se reduce al bajar su Vitalidad.
- Muertebendita contra enemigo resistente consume una barra completa y reinicia su única barra de Postura.
- En jefes, el cambio de fase conserva el 40 % de la Postura acumulada.

Presupuestos iniciales de Postura máxima:

| Arquetipo | Postura máxima |
|---|---:|
| Normal ligero | 70–100 |
| Normal estándar | 90–130 |
| Normal pesado | 120–170 |
| Resistente | 150–230 |
| Especial / élite | 180–280 |
| Jefe | 250–400 |

Objetivo de presión sostenida para provocar ruptura, sin contar ventanas en las que el enemigo se aleja o fuerza defensa:

- Normal: 4–8 s.
- Resistente: 8–15 s.
- Especial / élite: 10–20 s.
- Jefe: 15–30 s por barra, con variación por fase y repertorio.

Estos intervalos son objetivos de encuentro, no un multiplicador universal de daño a Postura. Cada movimiento declara presión propia, y la recuperación real se calcula con la curva de Vitalidad ya configurada.

## 7. Resistencias, vulnerabilidades e inmunidades

La derivación de defensa plana y absorción desde atributos queda centralizada en [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md). Este documento conserva los perfiles de contenido y sus bandas de resistencia; la mitigación ordinaria efectiva por tipo respeta el límite común del 60 % descrito en esa especificación.

La defensa plana y la resistencia porcentual siguen siendo etapas distintas. La resistencia total ordinaria se limita a **60 %**, conforme a la regla de diseño del proyecto; los escudos pueden tener una excepción explícita. Defensa no equivale a absorción.

### 7.1 Bandas de resistencia por tipo de daño

| Perfil | Resistencia |
|---|---:|
| Débil | −25 % a −10 % |
| Neutral | −5 % a +10 % |
| Resistente | +20 % a +35 % |
| Muy resistente | +40 % a +50 % |
| Resistencia extrema ordinaria | +55 % a +60 % |
| Inmune | 100 % por regla explícita, no por acumulación porcentual |

Una resistencia negativa representa vulnerabilidad porcentual y debe almacenarse de forma inequívoca como tal. La resistencia ordinaria acumulada de equipo, estado y atributo se limita al 60 %. Además, al combinar resistencia y absorción ordinarias derivadas, de equipo y de estado, la mitigación combinada efectiva por tipo tampoco puede superar el 60 %. Esto no impide una inmunidad explícita definida por diseño.

### 7.2 Multiplicador de vulnerabilidad

Se utiliza un multiplicador independiente:

| Vulnerabilidad | Multiplicador |
|---|---:|
| Exposición leve | ×1,15 |
| Debilidad clara | ×1,25 |
| Debilidad marcada | ×1,50 |

El multiplicador ×1,50 de afinidad energética ya confirmado conserva su significado y se aplica una sola vez en su etapa. No se debe duplicar como vulnerabilidad elemental adicional por la misma relación.

Si un componente tiene resistencia y vulnerabilidad explícitas, ambas se componen una sola vez: primero defensa plana, después resistencia porcentual limitada, después afinidad aplicable y finalmente multiplicador de vulnerabilidad propio del perfil. El resultado se registra por componente. Una inmunidad explícita prevalece y produce cero daño.

### 7.3 Reglas de contenido

- Un enemigo común debe tener como máximo una resistencia marcada y una debilidad clara; no se deben llenar todos los tipos con inmunidades.
- Un enemigo resistente debe presentar al menos una alternativa útil: otro tipo de daño, Postura, contraataque, entorno o vulnerabilidad contextual.
- Un jefe puede cambiar sus resistencias entre fases, pero el cambio debe ser anunciado por su comportamiento, aspecto o contexto.
- Ningún jefe puede ser resistente al 60 % a todos los tipos de daño y además tener defensa plana elevada. Eso invalidaría la diversidad de armas y alargaría el combate sin añadir decisiones.
- Las inmunidades se reservan para entidades cuya ficción y mecánica las justifiquen. Una inmunidad no se utiliza para forzar al jugador a usar una única arma sin ofrecer señales y alternativas.

## 8. Defensa plana y prevención de daño nulo accidental

Se mantiene la fórmula de dominio actualmente documentada:

[
D_{plano}=max(0,P-DEF)
]

[
D_{final}=D_{plano}(1-R)M_{afinidad}M_{vulnerabilidad}
]

La defensa plana de un enemigo se calibra respecto al daño esperado del jugador de esa zona, no como una cifra universal. Para evitar que una defensa plana convierta ataques válidos en daño cero:

- el ataque básico de referencia de una configuración competente debe superar la defensa plana del enemigo por al menos el 40 % de su potencia previa a defensa;
- ataques rápidos de bajo daño pueden tener una defensa plana efectiva menor, mediante perfil por componente o categoría;
- si un ataque no está diseñado para superar la defensa, el contenido debe declararlo como ineficaz y proporcionar otra vía táctica;
- no se añade un suelo de daño oculto: cualquier daño mínimo debe ser una regla explícita y testeada.

La alternativa de defensa no lineal basada en la relación ataque/defensa estudiada en las referencias Soulslike queda como posible revisión futura; esta especificación no cambia silenciosamente la fórmula que ya usa el dominio.

## 9. Construcción de perfiles de ataque

Cada ataque enemigo debe definir, como mínimo:

- identificador estable y categoría (normal, pesado, estocada, barrido, agarre, especial imbloqueable u otra);
- alcance, forma/área, altura y condiciones de impacto;
- anticipación, tiempo activo y recuperación;
- velocidad de desplazamiento o proyectil;
- componentes de daño y tipo de cada uno;
- potencia base y multiplicadores de movimiento;
- presión de Postura;
- respuestas válidas: bloqueo, desvío, esquiva, salto, contraataque contextual u otra;
- consecuencias de cada respuesta correcta e incorrecta;
- seguimiento, rotación, interrupción y reglas de cancelación;
- estados, derribo, aturdimiento o vulnerabilidad que pueda aplicar;
- restricciones de uso, enfriamiento y reglas de repetición.

Los enemigos normales solo pueden usar ataques normales, pesados y estocadas. Los demás tipos pueden acceder al catálogo completo, pero cada repertorio se diseña individualmente. La estocada conserva su contraataque contextual específico inspirado funcionalmente en Mikiri.

## 10. Perfiles de referencia completos

Estos perfiles son ejemplos de calibración para comprobar la interacción de todas las variables. No son enemigos obligatorios del GDD ni contenido narrativo cerrado.

### 10.1 Guardián acorazado — enemigo resistente

- Vitalidad: 12.000 PV, 3 barras de 4.000.
- Postura máxima: 210.
- Alcance: corto/medio, 1,5–3,5 m.
- Velocidad de movimiento: 2,8 m/s.
- Daño: físico neutral; resistencia física +35 %; fuego −15 %.
- Ataques:
  - golpe normal: startup 0,55 s, activo 0,15 s, recuperación 0,65 s, daño final objetivo 10–14 %;
  - golpe pesado: startup 0,95 s, activo 0,22 s, recuperación 1,10 s, daño final 18–22 %;
  - estocada: startup 0,70 s, alcance 4 m, recuperación 0,80 s, respuesta contextual de contraataque.
- Contrajuego: castigar recuperación, usar fuego, romper Postura o ejecutar tres Muertebenditas.
- Duración objetivo: 75–130 s en banda intermedia.

### 10.2 Acechador de ceniza — élite móvil

- Vitalidad: 18.000 PV, 2 barras de 9.000.
- Postura máxima: 230.
- Alcance: corto/largo, 1–6 m.
- Velocidad de movimiento: 5,5 m/s; embestida 10 m/s.
- Resistencia: fuego +25 %; oscuridad −20 %; resto neutral.
- Ataques:
  - doble corte: startup 0,35 s por primer golpe, intervalo 0,30 s, recuperación final 0,70 s; daño total de secuencia 14–20 %;
  - barrido: startup 0,75 s, activo 0,25 s, recuperación 0,85 s, radio 3 m;
  - embestida: startup 0,90 s, alcance 7 m, recuperación 1,00 s;
  - proyectil de ceniza: alcance 7–16 m, velocidad 18 m/s, daño 8–12 %.
- Contrajuego: respuesta de barrido, castigo tras embestida, distancia contra doble corte y daño de oscuridad.
- Duración objetivo: 90–160 s en banda intermedia/avanzada.

### 10.3 Coloso de la grieta — jefe de cuatro fases

- Vitalidad: 40.000 PV, 4 fases de 10.000.
- Postura máxima: 340.
- Alcance: contacto a zona, 0–18 m.
- Movimiento: 2,5 m/s; embestida 8 m/s.
- Defensas: físico +20 %, fuego +35 %, hielo −15 %, electricidad −10 %.
- Fase 1: ataques normales, pesados y barridos; área de barrido 5 m.
- Fase 2: añade estocadas y embestida; conserva 40 % de la Postura acumulada al entrar.
- Fase 3: añade proyectiles de 18 m/s y zona anunciada de radio 4 m; hielo y electricidad siguen siendo alternativas.
- Fase 4: combina ataques previos y un especial imbloqueable con startup mínimo de 1,1 s, zona anunciada y daño final objetivo de 30–35 %.
- Duración objetivo: 4–6 min contra una configuración avanzada adecuada.
- Las transiciones respetan la ventana vulnerable y la transición invulnerable ya definidas en el sistema de fases.

### 10.4 Heraldo del Vacío — jefe final de cinco fases

- Vitalidad: 60.000 PV, 5 fases de 12.000.
- Postura máxima: 390.
- Alcance: 1–25 m.
- Movimiento: 4,5 m/s; desplazamiento especial 9 m/s.
- Defensas variables por fase: no más de +35 % de resistencia ordinaria a un tipo y al menos una debilidad legible por fase.
- Repertorio: ataques normales, pesados, estocadas, barridos, agarres, proyectiles y especiales imbloqueables.
- Ataques especiales: startup 1,2–1,6 s; el área debe estar señalizada y permitir respuesta contextual.
- Cambios de fase: nuevas combinaciones, alcance o afinidades; no se aumenta simultáneamente la Vitalidad restante mediante curación.
- Duración objetivo: 5–7 min en banda final.

## 11. Fórmulas de calibración de encuentros

Para cada encuentro se calcula:

[
T_{estimado}=rac{HP_{total}}{DPS_{efectivo}}
]

El DPS efectivo se mide después de todas las defensas y durante una simulación completa, incluyendo tiempos sin oportunidad de ataque. La ecuación es una métrica de comprobación, no un sustituto de la simulación.

Para estimar el daño recibido por un ataque:

[
D_{recibido}=HP_{jugador}cdot q
]

donde (q) es el porcentaje objetivo de la tabla de ataques. El perfil ofensivo del enemigo se ajusta para que el daño final después de las defensas del jugador alcance ese presupuesto en la zona de referencia.

Para cada componente de daño:

[
D_{componente}=max(0,P-DEF)cdot(1-R)cdot M_{afinidad}cdot M_{vulnerabilidad}
]

con resistencia ordinaria limitada al intervalo de contenido permitido y con inmunidad explícita evaluada como regla independiente. Se conserva el orden de resolución y la trazabilidad por componente.

## 12. Criterios de aceptación

Un encuentro pasa la calibración cuando:

1. Su duración media cae dentro de su banda objetivo para el nivel/equipo previsto.
2. Una configuración competente puede dañar al enemigo con más de una estrategia razonable.
3. Resistencias y vulnerabilidades cambian decisiones, pero ninguna combinación invalida todo el repertorio.
4. Los ataques tienen una respuesta identificable y una anticipación coherente con su daño, alcance y velocidad.
5. Los ataques en cadena se prueban como secuencias completas.
6. La Postura ofrece una ruta de victoria distinta del daño directo, sin volver trivial la Vitalidad.
7. Los jefes mantienen sus fases y transiciones; una sola aplicación de daño no puede saltarse fases.
8. El jugador puede sobrevivir a un error ordinario y tiene oportunidad de recuperarse; los ataques especiales castigan errores repetidos o una respuesta incorrecta.
9. No existe daño cero accidental por defensa plana, ni acumulación de resistencia por encima de los límites ordinarios.
10. El mismo perfil produce resultados deterministas con la misma semilla y configuración.

## 13. Matriz mínima de simulación

Cada arquetipo debe probarse contra:

- las tres clases iniciales y una configuración híbrida;
- armas ligeras/rápidas, pesadas/lentas y perfiles mágicos;
- daño físico puro, elemental puro y mixto;
- configuraciones con y sin debilidad explotada;
- jugador con defensa baja, media y alta;
- jugador que responde correctamente y jugador que falla una de cada tres respuestas;
- combate de presión continua y combate con interrupciones/distancia;
- límites inferior, medio y superior del rango de Vitalidad del arquetipo.

Métricas que se registran: duración, daño por segundo efectivo, daño recibido, errores defensivos, rupturas de Postura, Muertebenditas, consumo de energía, frecuencia de vulnerabilidad explotada y proporción de daño por tipo.

## 14. Parámetros que quedan versionados para la primera calibración

| Parámetro | Valor / límite v1.0 |
|---|---|
| Vitalidad de jefe principal | 30.000–50.000 PV |
| Vitalidad de jefe final | 45.000–70.000 PV |
| Duración objetivo de jefes | 3–7 min |
| Resistencia ordinaria máxima | 60 % |
| Vulnerabilidad marcada | ×1,50 |
| Vulnerabilidad clara | ×1,25 |
| Exposición leve | ×1,15 |
| Postura de jefe | 250–400 |
| Conservación de Postura al cambiar fase | 40 % |
| Recuperación normal base | 5 %/s |
| Recuperación bajo presión base | 0,5 %/s |
| Daño de ataque normal individual | normalmente ≤25 % de HP de referencia |
| Daño especial anunciado | 25–40 % de HP de referencia |

## 15. Relación con los documentos existentes

Este documento complementa y no reemplaza:

- `combat-mathematical-model.md`: pipeline y reglas matemáticas generales.
- `offensive-damage-calculation.md`: cálculo ofensivo implementado.
- `defensive-damage-calculation.md`: defensa plana, resistencia y vulnerabilidad.
- `combat-impact-application.md`: aplicación inmutable a Vitalidad y Postura.
- `posture-pressure-and-recovery.md`: presión y recuperación de Postura.
- `boss-phase-transitions.md`: fases, ventana vulnerable e invulnerabilidad.
- `derived-statistics-growth-model.md`: atributos y estadísticas derivadas.

Los números de este documento son una línea base de contenido y balance. Su inclusión en el repositorio no afirma que la simulación ejecutable ya haya demostrado su equilibrio. El siguiente paso técnico, cuando exista el banco de simulación, será convertir estos perfiles y criterios en pruebas automatizadas de encuentros.
