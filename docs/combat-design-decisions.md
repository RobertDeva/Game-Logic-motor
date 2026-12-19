# Mythical Exodus — registro de decisiones del sistema de combate

**Estado:** registro vivo de decisiones funcionales aprobadas  
**Última actualización:** 2026-12-15  
**Repositorio de referencia del juego:** `RobertDeva/Game-Logic-motor`  
**Rama:** `main`

## Propósito y autoridad

Este documento conserva las decisiones funcionales aprobadas durante el diseño del combate para que no dependan del contexto de una conversación.

- **Aprobada:** decisión confirmada expresamente por el usuario.
- **Recuperada:** decisión respaldada por una conversación histórica o una auditoría, pendiente de contrastar si existe alguna duda de procedencia.
- **Pendiente:** cuestión que todavía no se ha decidido.
- **Propuesta:** solución sugerida, no aprobada.

Este registro describe el comportamiento deseado de Mythical Exodus. No afirma que una mecánica esté implementada solo porque esté especificada. El estado del código se documenta por separado.

Cuando una especificación matemática, una auditoría antigua o una implementación contradiga una decisión funcional aprobada más reciente, debe señalarse la contradicción y adaptar la especificación o el código; no se debe cambiar silenciosamente la decisión funcional.

El framework multijuegos debe conservar mecanismos genéricos reutilizables. Las reglas específicas de Mythical Exodus permanecen en este repositorio y no deben trasladarse al núcleo genérico como políticas universales.

---

## Decisión COMBAT-001 — Recuperación de Postura bajo presión

**Estado:** Aprobada e integrada en `main` mediante PR #8; CI de compilación y pruebas completado correctamente  
**Fecha de confirmación en esta revisión:** 2026-12-07

### Regla

La recuperación bajo presión equivale al 10 % de la tasa normal individual del combatiente. Conserva proporcionalmente las mejoras derivadas de atributos de la recuperación normal. La penalización por Vitalidad aprobada se aplica a ambas tasas.

| Estado | Tasa base |
|---|---:|
| Sin presión | 5–8 % de Postura máxima por segundo |
| Bajo presión | 10 % de la tasa normal (0,5–0,8 %/s) |

La tasa normal progresa desde el 5 % hasta el 8 % mediante los atributos correspondientes. Bajo presión se utiliza siempre el 10 % de la tasa normal individual, antes de aplicar el multiplicador de Vitalidad.

La penalización por Vitalidad se aplica a ambas tasas:

- No hay penalización con Vitalidad total igual o superior al 80 %.
- Por debajo del 80 %, cada descenso de cinco puntos porcentuales reduce otro 10 % de la velocidad de recuperación restante.
- La reducción es compuesta y se interpola continuamente, no se aplica mediante escalones discretos.
- Se aplica al jugador y a los enemigos.
- La proporción se calcula con la Vitalidad total restante respecto a la Vitalidad máxima total, incluyendo todas las barras cuando existan.

### Resolución de la divergencia de auditoría

La auditoría anterior y la implementación posterior sustituyeron incorrectamente la relación del 10 % por una tasa fija del 0,5 %/s. La regla aprobada es proporcional: la recuperación bajo presión equivale al 10 % de la tasa normal derivada de ese combatiente.

La implementación aplica la curva de Vitalidad tanto a la tasa normal derivada (5–8 %/s) como a su 10 % bajo presión (0,5–0,8 %/s). Las pruebas verifican varios valores de tasa normal y su correspondencia proporcional.

La interpretación de una tasa fija independiente de los atributos queda obsoleta y no debe conservarse como comportamiento vigente.

---

## Decisión COMBAT-002 — Bloqueo perfecto como redirección de fuerza

**Estado:** Aprobada e integrada en el coordinador central de impactos  
**Fecha:** 2026-12-07

### Naturaleza de la mecánica

El bloqueo perfecto es una técnica defensiva que desvía la fuerza del ataque enemigo hacia el propio atacante. No es una respuesta universal ni un reflejo automático de cualquier ataque.

La redirección es unidireccional y se aplica a la distribución del potencial de impacto/resonancia:

| Quién ejecuta el bloqueo perfecto | Defensor | Atacante |
|---|---:|---:|
| Jugador | Recibe el 10 % | Recibe el 90 % redirigido |
| Enemigo | Recibe el 10 % | No recibe el 90 %; se descarta |

Cada receptor que recibe una fracción aplica su propia respuesta estructural (Estabilidad postural, equipo y demás parámetros de resonancia). Por ello, la presión postural final puede no conservar una proporción aritmética exacta de 10:90.

### Ataques compatibles

El bloqueo perfecto solo es válido contra:

- Tajos, independientemente de que su trayectoria sea vertical, horizontal o diagonal.
- Estocadas.

Está disponible con todas las armas; no exige llevar escudo.

No es válido contra:

- Barridos.
- Agarres.
- Ataques de área.

Esta clasificación por movimiento sustituye la lista funcional anterior de “golpe físico convencional / ataque pesado / estocada” como criterio de elegibilidad. La fuerza o categoría de peso de un tajo no lo excluye por sí sola: si es un tajo, admite bloqueo perfecto, sujeto a la ventana correcta.

La lista de compatibilidades debe formar parte de los datos/definición del ataque. La técnica no debe neutralizar automáticamente ataques que exijan otra respuesta.

### Requisitos del defensor

La capacidad técnica del defensor no modifica esta mecánica ni la distribución de fuerza. No se debe escalar el 90/10 mediante Fuerza, Destreza, nivel o una estadística técnica.

La compatibilidad del ataque y la ejecución temporal correcta determinan si la respuesta puede producirse. No se añade una comprobación de capacidad técnica del defensor.

### Consecuencia arquitectónica

Debe existir una única interpretación funcional del bloqueo perfecto. `ImpactResonanceCalculator` puede conservar la responsabilidad matemática de la resonancia y la distribución; el resolvedor de acciones/defensa debe decidir si el ataque admite esta respuesta y coordinar su aplicación. No deben coexistir dos resolvedores con reglas incompatibles.

La definición genérica previa de “desvío perfecto” en el modelo matemático debe revisarse contra esta decisión para evitar que parezca una mecánica universal o separada sin aprobación.

### Aclaración arquitectónica — punto único de resolución

El bloqueo perfecto y el desvío perfecto son nombres que se habían utilizado para el mismo mecanismo; no representan acciones ni sistemas separados.

La resolución debe tener **un único punto central de coordinación**, responsable de ejecutar una sola vez el flujo completo:

1. Comprobar la elegibilidad de la respuesta según la definición del ataque y las condiciones temporales/contextuales.
2. Coordinar el cálculo de la redirección de fuerza conforme a esta decisión.
3. Aplicar una sola vez las consecuencias correspondientes al defensor y al atacante, respetando la distribución 10/90 y la regla especial cuando el defensor es un enemigo.
4. Entregar el resultado coherente al flujo general de resolución del combate.

La responsabilidad matemática de calcular la resonancia y la distribución permanece encapsulada en `ImpactResonanceCalculator`. `CombatImpactResolutionCoordinator` es el único punto de coordinación: valida elegibilidad y ventana, solicita la resonancia y controla la aplicación de los resultados. El antiguo `PerfectDeflectResolver` fue retirado; no debe reintroducirse un flujo paralelo.

La primera consolidación de código se implementa en `CombatImpactResolutionCoordinator`: este es el único punto de coordinación del bloqueo perfecto; `ImpactResonanceCalculator` conserva únicamente la responsabilidad matemática y `PerfectDeflectResolver` se retiró para eliminar la resolución paralela incompatible. La aplicación de estados se entrega a consumidores tipados. La ventana temporal concreta continúa siendo suministrada por el sistema de acciones, ya que su unidad y amplitud no están fijadas.


---

## Decisión COMBAT-003 — Esquiva física sin invulnerabilidad

**Estado:** Decisión funcional recuperada y confirmada por el usuario en esta revisión  
**Fecha de confirmación de continuidad:** 2026-12-07  
**Origen histórico:** conversación “Diseño del núcleo lógico (30)”

### Regla fundamental

La esquiva no concede invulnerabilidad ni frames de invulnerabilidad. Las hitboxes de los ataques permanecen activas durante la animación de esquiva.

- Si la hitbox de un ataque alcanza al personaje mientras esquiva, el personaje recibe el impacto y el daño correspondiente.
- La esquiva evita el daño únicamente si el desplazamiento físico permite salir de la trayectoria o del radio efectivo del ataque antes de la colisión.
- Una dirección de esquiva incorrecta puede dejar al personaje dentro de la trayectoria y provocar que reciba el impacto.
- La eficacia depende de la geometría y trayectoria del ataque, del momento de colisión y del desplazamiento real del personaje.

### Estadísticas independientes

| Estadística | Responsabilidad |
|---|---|
| Velocidad de esquiva | Determina la rapidez de ejecución del comando/desplazamiento. Una ejecución más rápida permite responder más tarde y aprovechar ventanas de reacción más pequeñas. |
| Distancia de esquiva | Determina cuánto espacio recorre el personaje. No reduce por sí misma el tiempo de ejecución. |

La velocidad de esquiva y la distancia de esquiva son propiedades distintas. No deben combinarse en una única magnitud ni confundirse con invulnerabilidad.

### Dirección y trayectoria

La dirección elegida debe permitir abandonar la trayectoria efectiva del ataque, no limitarse a aumentar la distancia respecto al enemigo.

Reglas de dirección recuperadas:

| Trayectoria del ataque | Respuesta espacial de referencia |
|---|---|
| Tajo vertical | Desplazamiento lateral, a izquierda o derecha |
| Tajo horizontal | Retroceso para salir del alcance lateral del arma |
| Tajo diagonal | Desplazamiento hacia el lado desde el que se origina el movimiento del arma |
| Estocada | Desplazamiento lateral |
| Barrido | Salto o retroceso |
| Área circular | Dirección de salida más cercana y viable |
| Área direccional | Abandonar la zona de afectación |

Estas reglas son referencias espaciales, no garantías automáticas de evasión. Cada ataque concreto debe declarar su trayectoria, alcance, geometría y extensión espacial; la resolución debe evaluar el desplazamiento real contra esa geometría.

Para ataques de área, la dirección óptima depende de la distancia hasta el límite efectivo en cada dirección. No tiene que ser siempre hacia atrás: puede ser lateral, diagonal o incluso hacia delante si esa ruta permite salir antes del área.

### Uso de consumibles durante acciones de combate y defensa

Los consumibles tienen una animación de uso propia; no producen un efecto instantáneo al introducir el comando. Por tanto, no pueden utilizarse simultáneamente con una acción de combate o defensa. Mientras el personaje ejecute una acción incompatible, el uso de consumibles queda bloqueado: el comando no puede iniciar la utilización del objeto durante ese estado. El personaje debe disponer de una oportunidad compatible para iniciar y ejecutar la animación del consumible, sin solaparla con esas acciones.

La autorización específica de utilizar consumibles durante la carrera se mantiene: la carrera es una acción de movimiento y el uso solo se permite cuando la combinación sea compatible. Durante el salto y la esquiva siguen estando prohibidos.

### Compromiso y acciones durante la esquiva

La esquiva es una excepción al sistema general de cancelación del jugador:

- La esquiva no puede cancelarse para sustituirla por otra acción.
- Durante su animación se pueden ejecutar acciones compatibles, incluidas acciones ofensivas.
- No se permite utilizar consumibles durante la esquiva.
- Durante la esquiva no se puede bloquear ni saltar.
- La acción concurrente no cancela el desplazamiento de esquiva; el motor debe coordinar ambas acciones/animaciones cuando la combinación esté permitida.

### Filosofía de combate relacionada

- El jugador puede cancelar sus acciones si reacciona a tiempo y la acción/ventana lo permite.
- Los enemigos no pueden cancelar libremente las acciones que ya iniciaron.
- La progresión del personaje mejora sus capacidades (por ejemplo, velocidad y distancia de esquiva), pero no sustituye la lectura del ataque ni la elección correcta del jugador.
- Un personaje con atributos elevados que esquiva en la dirección incorrecta sigue siendo alcanzable.

### Requisitos lógicos derivados (no son nuevas reglas de balance)

Para implementar la esquiva sin invulnerabilidad, el dominio necesitará poder representar y evaluar:

1. La trayectoria temporal del personaje durante la esquiva.
2. La trayectoria y ventana activa del ataque.
3. La geometría de hitboxes del ataque y el volumen de colisión del personaje.
4. La dirección y distancia efectivas del desplazamiento.
5. El instante de intersección entre ambos volúmenes.
6. La resolución normal del impacto cuando exista intersección.
7. La compatibilidad entre la esquiva y acciones concurrentes permitidas.

La detección debe contemplar el movimiento entre muestras temporales para no omitir colisiones cuando un objeto atraviese otro entre dos ticks. La técnica concreta de detección y la unidad temporal canónica son decisiones de implementación, no nuevas reglas de diseño.

---

## Decisión COMBAT-004 — Respuestas válidas por ataque y contraataques contextuales

**Estado:** Diseño funcional recuperado de la conversación original; matriz general aprobada, compatibilidad concreta por movimiento pendiente de datos  
**Fecha de recuperación y consolidación:** 2026-12-07  
**Origen histórico:** conversación “Diseño del núcleo lógico (30)”

### Principio rector

No todos los ataques pueden neutralizarse de la misma manera. Cada ataque debe declarar qué respuestas admite. El jugador no debe poder mantener el bloqueo y neutralizar indiscriminadamente cualquier movimiento.

La mayoría de los ataques admiten varias respuestas posibles. **Los ataques de área son la excepción:** su respuesta defensiva consiste en abandonar la zona efectiva.

Las cinco familias de respuesta identificadas son:

1. **Esquiva:** evitar espacialmente la trayectoria o zona efectiva.
2. **Salto:** superar ataques cuya geometría y trayectoria permitan evadirlos verticalmente.
3. **Bloqueo:** detener o amortiguar el impacto mediante arma o escudo, si el ataque lo permite.
4. **Bloqueo perfecto:** ejecutar la redirección en el instante correcto, únicamente contra las clases de ataque compatibles establecidas en COMBAT-002.
5. **Contraataque contextual:** acción ofensiva que solo puede ejecutarse contra ataques concretos y cuando se cumplen sus condiciones.

Bloqueo y bloqueo perfecto son respuestas diferentes. No se añade una acción universal de “parada” o “desvío” separada de ellas sin una decisión de diseño expresa.

### Matriz de referencia por familia de movimiento

La siguiente matriz conserva las respuestas espaciales y las posibilidades conversadas. “Según el ataque” significa que la definición del movimiento individual debe autorizar esa respuesta; no es una garantía universal para toda la familia.

| Familia de movimiento | Esquiva | Salto | Bloqueo normal | Bloqueo perfecto |
|---|---|---|---|---|
| Tajo vertical | Sí; lateral | No por defecto | Sí; con cualquier arma | Sí; con cualquier arma |
| Tajo horizontal | Sí; según trayectoria, normalmente retroceso | Sí, únicamente si es de media o baja altura | Sí; con cualquier arma | Sí; con cualquier arma |
| Tajo diagonal | Sí; hacia el lado de origen del arma | No por defecto | Sí; con cualquier arma | Sí; con cualquier arma |
| Estocada | Sí; lateral | No | Sí; únicamente con escudo | Sí; con cualquier arma |
| Barrido | Sí; cuando la geometría lo permita | Sí | No | No |
| Ataque de área | Sí; abandonar el área por la salida viable más cercana | No | No | No |

La matriz es una guía de familias, no sustituye los metadatos del movimiento concreto. Dos ataques de una misma familia pueden tener alcances, velocidades, alturas, trayectorias, ventanas activas y respuestas permitidas diferentes.

Para esta matriz, “tajo” comprende las trayectorias vertical, horizontal y diagonal. La altura es relevante para determinar si un tajo horizontal admite salto: solo lo admite cuando es de media o baja altura. La clasificación del ataque debe conservar los datos geométricos y funcionales necesarios, pero las respuestas aprobadas se rigen por esta matriz concreta.

### Datos que debe declarar cada ataque

Cada definición de ataque debe poder especificar, como mínimo:

- Trayectoria.
- Alcance.
- Área de impacto.
- Altura de impacto.
- Duración y ventana activa.
- Fuerza de impacto.
- Clase funcional del ataque.
- Si admite bloqueo normal, teniendo en cuenta que los tajos se pueden bloquear con cualquier arma y las estocadas solo con escudo.
- Si admite bloqueo perfecto, teniendo en cuenta que los tajos y las estocadas se pueden bloquear perfectamente con cualquier arma.
- Si admite salto; para tajos horizontales, solo si son de media o baja altura.
- Direcciones/condiciones de evasión espacial relevantes.
- Si admite contraataque y qué modalidad contextual permite.

La autorización de una respuesta pertenece a los datos/reglas del ataque, no a una lista global que permita indiscriminadamente todas las acciones.

### Ataques de área

Los ataques de área no permiten bloqueo normal, bloqueo perfecto ni contraataque como respuesta defensiva directa. El objetivo es salir de su zona efectiva.

La evaluación debe considerar la geometría y el radio/volumen real del área, la posición del personaje y la distancia hasta los límites en distintas direcciones. No se debe declarar una dirección segura solo por ser la respuesta recomendada: el personaje debe abandonar realmente la zona antes de que lo alcance el efecto.

### Contraataques específicos

El contraataque no es una respuesta defensiva universal. Solo aparece si el ataque concreto lo admite.

Se confirmó expresamente el siguiente caso:

**Contraataque después de esquivar un golpe vertical**

1. El enemigo inicia un golpe vertical.
2. El jugador esquiva lateralmente y evita realmente la trayectoria.
3. El enemigo entra en su fase de recuperación y todavía no ha recuperado su posición de combate.
4. El jugador inicia un ataque antes de que termine esa recuperación.
5. El ataque del jugador alcanza al enemigo.

Si el jugador espera demasiado y el enemigo recupera su posición, pierde esa oportunidad contextual.

Este contraataque es distinto del bloqueo perfecto: no redirige el impacto en el instante de contacto, sino que aprovecha el compromiso y la recuperación posterior del enemigo.

La ventana de recuperación es propia de cada movimiento/enemigo; no se impone un único tiempo universal. Otros contraataques deberán declararse individualmente en los ataques que los admitan. Los ejemplos sugeridos históricamente para ataques pesados, descendentes o criaturas no se consideran aprobados como reglas universales por el mero hecho de haber sido propuestos.

### Consecuencias para el motor lógico

El núcleo debe separar:

- **Elegibilidad:** qué respuestas admite el ataque.
- **Solicitud:** qué acción intenta ejecutar el combatiente.
- **Validación contextual:** si la acción es válida en el estado, posición, orientación y tiempo actuales.
- **Resolución espacial:** si el desplazamiento realmente evita el volumen de impacto.
- **Resolución de impacto:** qué sucede si la colisión ocurre.
- **Oportunidad de contraataque:** si el ataque entró en recuperación y aún existe una ventana contextual.
- **Resultado:** impacto, evasión, bloqueo, bloqueo perfecto o contraataque.

Un `CombatActionValidator` que solo valide precondiciones no sustituye este sistema de elegibilidad por ataque ni la resolución espacial/temporal.

### Estado de implementación según la auditoría

La auditoría de fidelidad aportada identificó el catálogo completo de respuestas contextuales como parcial: existen componentes para resolver algunas consecuencias, pero no el sistema integral que conecta cada ataque con sus respuestas permitidas. La existencia de un validador de acciones no demuestra que la matriz esté implementada.

Pendiente de implementación/verificación:

1. Contrato de datos de respuestas permitidas por ataque.
2. Validación de compatibilidad entre ataque y respuesta.
3. Integración de bloqueo normal y perfecto con esa elegibilidad.
4. Resolución física de esquivas y saltos contra trayectorias/hitboxes.
5. Ventanas contextuales de contraataque ligadas a la recuperación de cada movimiento.
6. Pruebas de integración de todas las combinaciones permitidas y rechazadas.


## Decisión COMBAT-005 — Flexibilidad de cancelación y compromiso de acciones

**Estado:** Principio funcional recuperado y confirmado en la conversación original; ventanas concretas por acción pendientes de especificación  
**Fecha de recuperación y consolidación:** 2026-12-07  
**Origen histórico:** conversación “Diseño del núcleo lógico (30)”

### Principio del jugador

El jugador debe disponer de una flexibilidad reactiva comparable a la del shinobi de Sekiro. Puede interrumpir una acción en curso para responder a una amenaza o cambiar de iniciativa, en lugar de quedar atrapado sistemáticamente en la animación iniciada.

Transiciones expresamente utilizadas como ejemplos del principio:

- Atacar → bloquear.
- Atacar → bloqueo perfecto.
- Atacar → esquivar.
- Atacar → saltar.
- Bloquear → atacar.
- Bloqueo perfecto → contraatacar.
- Saltar → atacar.
- Carrera → esquivar o bloquear.

La lista ilustra la flexibilidad buscada; no significa que toda transición deba ocurrir en cualquier instante ni que se ignoren las condiciones del estado actual. Cada acción conserva sus propiedades y ventanas temporales.

### Excepción: esquiva

La esquiva no puede cancelarse para sustituirla por otra acción. Sin embargo, durante su animación pueden ejecutarse acciones concurrentes compatibles.

- Se permiten acciones ofensivas compatibles durante la esquiva.
- No se permite utilizar habilidades, artes de combate ni consumibles durante la esquiva.
- No se permite bloquear durante la esquiva.
- No se permite saltar durante la esquiva.
- Ejecutar una acción concurrente no cancela ni reemplaza el desplazamiento de esquiva.

Esta excepción es deliberada y debe respetarse en el modelo de acciones y en la coordinación de animaciones.

### Acciones durante la carrera

Durante la carrera se pueden ejecutar acciones ofensivas compatibles sin interrumpir automáticamente el desplazamiento. La acción ofensiva se coordina con la carrera, que continúa mientras la combinación sea compatible. También pueden ejecutarse habilidades y artes de combate durante la carrera, siempre que sean compatibles con ella; su ejecución no interrumpe automáticamente la carrera. También se permite utilizar objetos consumibles durante la carrera, siempre que su uso sea compatible con el movimiento; su utilización no interrumpe automáticamente la carrera.

### Acciones encadenadas durante el salto

Durante el salto se pueden ejecutar acciones encadenadas/concurrentes sin cancelar ni reemplazar automáticamente el salto. El contacto con una superficie y el aterrizaje no interrumpen, cancelan ni modifican por sí mismos la ejecución de una acción que ya esté en curso; la acción conserva su ejecución conforme a sus propias reglas y fases aunque el personaje toque el suelo durante ella. Una vez aterrizado, el personaje puede iniciar una nueva acción terrestre aunque la acción iniciada en el aire siga ejecutándose, siempre que ambas acciones sean compatibles. La compatibilidad se evalúa conforme a las reglas generales de acciones concurrentes; si la combinación no es compatible, la nueva acción deberá esperar a que termine la acción en curso. No se crea una excepción especial de cancelación ni se interrumpe la acción anterior por el mero inicio de la nueva. Se permiten expresamente:

- Ataques.
- Bloqueo normal.
- Bloqueo perfecto.
- Habilidades.
- Artes de combate.

Estas acciones se ejecutan mientras continúa el salto; no lo interrumpen por el mero hecho de iniciarse. Las habilidades y artes de combate deben ser compatibles con el movimiento aéreo. El bloqueo normal y el bloqueo perfecto siguen sujetos a las reglas de elegibilidad del ataque, compatibilidad del movimiento y ventana temporal definidas en COMBAT-002 y COMBAT-004. Al ejecutar un **bloqueo normal** durante el salto, el personaje recibe un empuje físico como respuesta al impacto, porque carece de una base de apoyo estable. Se trata de una respuesta física de empuje, no de una penalización abstracta ni de una animación arbitraria. La dirección del empuje depende de la dirección de la fuerza del impacto recibido: puede desplazar al personaje hacia atrás, lateralmente o hacia delante, según cómo actúe esa fuerza. La intensidad del empuje aumenta con la fuerza del ataque bloqueado: a mayor fuerza del impacto, mayor desplazamiento físico provocado. Esta relación expresa una dependencia proporcional en sentido funcional, pero no fija una fórmula, coeficiente ni escala numérica. El empuje modifica únicamente el desplazamiento del personaje: no altera su orientación ni provoca una rotación corporal como consecuencia directa del impacto. El desplazamiento se aplica de forma inmediata, en el instante de la respuesta al bloqueo; no se mantiene una fuerza de empuje sostenida ni una aceleración continuada después de ese instante. Esta reacción no se aplica al **bloqueo perfecto**: este consiste en desviar el ataque, por lo que no produce ese retroceso. El desplazamiento tiene un límite máximo de **2 metros**, incluso cuando la fuerza del ataque produciría un desplazamiento mayor. La conversión de fuerza del impacto a distancia de desplazamiento será **no lineal y de incrementos decrecientes**: al aumentar la fuerza del ataque, aumentará la distancia del empuje, pero cada incremento adicional de fuerza producirá un aumento progresivamente menor de distancia a medida que se aproxime al límite. Se conserva el límite máximo de **2 metros**. La fórmula y sus parámetros numéricos quedan definidos en COMBAT-006. El empuje puede modificar la trayectoria aérea que el personaje habría seguido normalmente, alterando la posición que alcanzará durante el salto, pero **no cancela ni termina el salto**: el movimiento aéreo continúa después de aplicar el desplazamiento. Ese cambio de posición puede sacar al personaje de la trayectoria de otro ataque que estuviera a punto de alcanzarlo y evitar ese impacto posterior. También puede desplazarlo accidentalmente hacia un enemigo, acercándolo lo suficiente para quedar dentro del alcance de otro ataque. Ambas consecuencias dependen exclusivamente de la nueva posición y trayectoria resultantes: el empuje no garantiza una ventaja defensiva ni ofensiva. El segundo ataque puede evitarse, alcanzar al personaje o encontrarlo ahora dentro de su alcance, según la geometría y la trayectoria reales. El desplazamiento debe respetar las colisiones físicas con el entorno: no puede atravesar paredes, columnas ni otros obstáculos sólidos. La posición resultante debe quedar limitada por la resolución normal de colisiones del mundo. Al encontrar un obstáculo sólido, el desplazamiento del empuje se detiene en el punto de contacto. No se produce rebote ni deslizamiento a lo largo de la superficie, y el desplazamiento restante se descarta. Si la nueva trayectoria lleva al personaje más allá del borde de una plataforma, el empuje puede sacarlo de ella; no existe protección automática contra una caída por estar ejecutando un bloqueo durante el salto. Las consecuencias posteriores de la caída se rigen por las reglas generales del mundo y no quedan redefinidas por esta mecánica. La autorización de estas acciones durante el salto no convierte el bloqueo ni el bloqueo perfecto en respuestas válidas contra ataques que no los admiten. El uso de objetos consumibles durante el salto no está permitido. Esta restricción se suma a la lista de acciones autorizadas y evita interpretar la compatibilidad aérea como permiso general para cualquier acción.

### Compromiso de los enemigos

Los enemigos no disponen de la misma cancelación reactiva libre que el jugador:

- No pueden cancelar voluntariamente un ataque ya iniciado para bloquear.
- No pueden cancelar un ataque para esquivar.
- No pueden interrumpir libremente una acción comprometida para cambiar instantáneamente a otra respuesta.
- Deben conservar el compromiso temporal propio de sus movimientos.

Esto no significa que todos los enemigos compartan la misma duración de compromiso. Los tiempos y las ventanas de recuperación dependen del movimiento y del enemigo. El principio es que no puedan borrar arbitrariamente el compromiso de una acción ya iniciada.

### Velocidades y ventanas de respuesta

La velocidad de ataque y las velocidades defensivas son relevantes para el ritmo del combate, pero sus responsabilidades deben mantenerse diferenciadas.

- **Velocidad de ataque:** modifica la duración de las tres fases del ciclo de ejecución de un ataque: inicio (*Startup*), ejecución (*Active*) y recuperación (*Recovery*). También modifica la duración de las ventanas de cancelación que existan dentro de las dos primeras fases.
- **Velocidad de esquiva:** conserva la responsabilidad específica definida en COMBAT-003; no determina las ventanas de respuesta de los bloqueos.
- **Velocidad de recuperación de acciones:** amplía las ventanas disponibles para introducir el comando de bloqueo normal y de bloqueo perfecto.

La ampliación de estas ventanas significa que el jugador dispone de más tiempo para emitir correctamente la respuesta antes del impacto. No significa que el bloqueo dure más, que su animación se ejecute más lentamente o que se retrase el ataque enemigo.

Esta regla no establece valores temporales, porcentajes ni multiplicadores. La calibración se realizará cuando exista un repertorio concreto de enemigos y movimientos que pueda simularse y probarse. No deben inventarse tiempos universales antes de disponer de esos datos.

Ninguna de estas velocidades concede invulnerabilidad ni garantiza que una respuesta espacial sea correcta. El compromiso y la recuperación de cada enemigo siguen dependiendo de la definición de su movimiento.

### Ventanas de cancelación y fases del movimiento

Las acciones deben declarar sus propias ventanas y transiciones válidas. No se establece una ventana universal de cancelación ni se asume que cualquier acción sea cancelable durante toda su duración.

La cancelación solo puede producirse durante las dos primeras fases del ciclo de ejecución:
1. **Inicio (*Startup*).**
2. **Ejecución (*Active*).**

Cuando un ataque se cancela durante *Active*, la cancelación es inmediata: su animación se interrumpe y su hitbox ofensiva se desactiva en ese mismo instante. El ataque no conserva actividad ofensiva ni puede producir nuevos impactos durante el resto de su ventana activa original.

Una vez que la acción entra en **recuperación (*Recovery*)**, ya no puede cancelarse. La recuperación representa el compromiso final del movimiento. La Velocidad de ataque puede reducir su duración, pero no habilita cancelaciones durante esa fase.

**Excepciones:** por ahora no existe ninguna mecánica contextual o especial definida que permita interrumpir una acción durante *Recovery*. La regla vigente es que no se puede cancelar en esa fase. Esto describe el alcance actual del diseño y no impide que una excepción se defina expresamente en el futuro.

La Velocidad de ataque también modifica la duración de las ventanas de cancelación situadas en *Startup* y *Active*. La definición de cada movimiento determina en qué momentos de esas fases existe una ventana válida y qué transiciones permite.

La acción sustituta **no hereda el impulso ni componentes de movimiento** de la acción cancelada. Su ejecución se determina por sus propias condiciones y por la transición coherente entre ambas acciones.

### Transición hacia la acción sustituta

Cuando una acción se cancela para sustituirla por otra, la transición debe realizarse tan rápido como sea posible, pero de forma coherente con el movimiento que se está interrumpiendo y con la acción que va a comenzar.

- La acción sustituta debe comenzar en el primer momento en que la transición pueda ejecutarse de manera fluida y natural.
- No se introduce una espera fija ni una demora artificial entre la cancelación y el inicio de la acción sustituta.
- La transición no debe parecer arbitraria ni provocar un salto visual o una ruptura injustificada de la continuidad del movimiento.
- No se fijan tiempos ni duraciones universales para esta transición. Su resolución debe respetar las condiciones de la acción y del movimiento concretos.

Esta regla define el objetivo funcional de la transición, no una técnica concreta de animación ni una duración ya calibrada.

La implementación debe representar al menos:

- Acción actual.
- Fase de la acción.
- Tiempo transcurrido.
- Ventanas de cancelación.
- Transiciones permitidas.
- Acciones concurrentes permitidas.
- Acciones incompatibles.
- Compromiso obligatorio.
- Interrupciones permitidas.
- Fase de recuperación.

Los valores temporales y las ventanas concretas para cada movimiento no quedan fijados por esta decisión; deberán definirse en los datos de cada acción y movimiento.

### Consecuencias para el motor lógico

La validación de una solicitud no basta para gestionar cancelaciones. Se requiere un ciclo de vida temporal de acciones que pueda decidir si una transición es legal en el instante actual, aplicar la interrupción cuando proceda y conservar las acciones no cancelables.

El modelo debe distinguir explícitamente:
1. Cancelar/reemplazar la acción actual.
2. Ejecutar una acción concurrente sin cancelar la actual (caso especial de la esquiva).
3. Rechazar una acción incompatible.
4. Mantener el compromiso obligatorio hasta la siguiente ventana o finalización.

### Estado de implementación según la auditoría

La auditoría original clasificó este subsistema como ausente: el validador de acciones comprueba solicitudes y precondiciones, pero no representa el ciclo de vida, las fases temporales ni las cancelaciones.

Pendiente:

1. Máquina/ciclo de vida temporal de acciones.
2. Modelo de fases y ventanas de cancelación por acción.
3. Matriz de transiciones permitidas para jugador.
4. Reglas de compromiso no cancelable para enemigos.
5. Tratamiento especial de acciones concurrentes durante esquiva, salto y carrera, incluyendo acciones ofensivas durante carrera; ataques, bloqueos, habilidades y artes de combate durante salto.
6. Aplicación de Velocidad de ataque a la duración de *Startup*, *Active*, *Recovery* y de las ventanas de cancelación dentro de *Startup* y *Active*.
7. Restricción de cancelaciones a *Startup* y *Active*, rechazándolas durante *Recovery*.
8. Aplicación de Velocidad de recuperación de acciones a las ventanas de respuesta de bloqueo normal y perfecto.
9. Pruebas temporales de transiciones permitidas, rechazadas y de límites exactos de ventana, una vez definidos los repertorios y sus tiempos.


---

## Decisión COMBAT-006 — Empuje por bloqueo normal durante el salto

**Estado:** Aprobada por delegación expresa del usuario para resolver esta cuestión con el criterio técnico más conveniente  
**Fecha:** 2026-12-09

### Regla y fórmula

Cuando el personaje realiza un bloqueo normal durante el salto, el impacto produce un desplazamiento físico puntual. La distancia depende tanto de la fuerza del impacto como de la resistencia estructural del personaje que recibe el empuje.

Se utiliza una curva exponencial de saturación:

\[
D=2\left(1-e^{-2,5\cdot\frac{I}{I+R}}\right)
\]

Donde:

- **D:** distancia de desplazamiento, en metros.
- **I:** magnitud de la fuerza del impacto bloqueado.
- **R:** resistencia estructural efectiva del personaje receptor.
- **2:** distancia máxima permitida, en metros.
- **2,5:** parámetro de curvatura inicial.

La razón \(I/(I+R)\) normaliza la fuerza del impacto frente a la resistencia del receptor y produce un valor entre 0 y 1. La fuerza del impacto y la resistencia deben expresarse en una escala compatible; la resistencia estructural debe ser positiva.

### Comportamiento de referencia

- Si el impacto es débil respecto a la resistencia del receptor, el desplazamiento será pequeño.
- Si la fuerza del impacto y la resistencia son iguales, el desplazamiento será aproximadamente **1,43 metros**.
- Si el impacto es muy superior a la resistencia, el desplazamiento se aproximará progresivamente a **2 metros**.
- La distancia nunca superará los **2 metros**.
- La curva tiene incrementos decrecientes: aumentar la fuerza produce cada vez menos desplazamiento adicional al acercarse al límite.

### Conservación de las reglas ya aprobadas

Esta fórmula cuantifica únicamente la distancia del empuje. No modifica las reglas ya establecidas:

- La dirección sigue la fuerza del impacto.
- El empuje se aplica inmediatamente como respuesta puntual, sin fuerza sostenida ni aceleración posterior.
- Modifica el desplazamiento, pero no la orientación del personaje.
- No cancela ni termina el salto.
- El bloqueo perfecto no produce este empuje.
- Se respetan las colisiones del entorno; ante un obstáculo, el desplazamiento se detiene en el contacto y se descarta el resto, sin rebote ni deslizamiento.
- El empuje puede alterar la trayectoria aérea y sus consecuencias espaciales, incluidas una posible caída o la exposición a otro ataque.

### Alcance y calibración

El valor \(k=2,5\) queda adoptado como parámetro inicial de diseño, no como resultado de una calibración de balance. Podrá ajustarse mediante simulaciones y pruebas de combate, conservando la forma de la curva, la normalización por resistencia y el límite de 2 metros, salvo que una futura decisión de diseño cambie expresamente esas reglas.

La fórmula define el comportamiento deseado; no afirma que el cálculo esté implementado en el código.

---

## Decisión COMBAT-007 — Conversión porcentual del daño directo a Vitalidad en Postura

**Estado:** Aprobada por el usuario  
**Fecha:** 2026-12-09

### Regla

Durante el combate, cada daño directo efectivo que reduzca la Vitalidad de un combatiente —jugador o enemigo— y que no sea consecuencia de una ejecución se refleja también en su Postura.

La reducción de Postura corresponde al mismo porcentaje de la Postura máxima que representa el daño efectivo recibido respecto a la Vitalidad máxima del objetivo:

\[
\Delta P = P_{\max}\cdot\frac{D_V}{V_{\max}}
\]

Donde:
- \(\Delta P\): reducción de Postura derivada del daño directo.
- \(P_{\max}\): Postura máxima del objetivo.
- \(D_V\): daño directo efectivo aplicado a Vitalidad.
- \(V_{\max}\): Vitalidad máxima total del objetivo.

Por tanto, perder un 5 % de la Vitalidad máxima por daño directo produce una reducción equivalente al 5 % de la Postura máxima. Los puntos absolutos de Vitalidad y Postura no se equiparan: la correspondencia es porcentual.

### Exclusiones y coexistencia con otras fuentes de presión

- El daño a Vitalidad que sea consecuencia de una ejecución no genera esta reducción derivada de Postura.
- Esta regla se refiere al daño directo durante el combate; no convierte automáticamente daño periódico, ambiental o pasivo en presión de Postura.
- Una acción puede aplicar presión de Postura por una causa independiente aunque no reduzca Vitalidad, si su definición así lo establece.
- La presión independiente de una acción y la reducción derivada del daño directo deben resolverse sin duplicar dos veces la misma contribución.

### Consecuencia documental

Esta decisión aclara la relación porcentual entre ambos valores y prevalece sobre formulaciones anteriores que indiquen que el daño directo a Vitalidad no se convierte en presión 1:1. Los informes de validación describen y verifican esta regla; no pueden sustituirla por una interpretación distinta.

La regla define el comportamiento funcional deseado y no afirma por sí sola que la conversión esté implementada en el código.

---

## Registro de divergencias resueltas y pendientes

| Tema | Estado tras esta revisión |
|---|---|
| Daño directo a Vitalidad reflejado porcentualmente en Postura, salvo ejecución | Definido en COMBAT-007; documentación matemática y validación alineadas |
| Detección/resolución de fuentes de daño e interacciones físicas sin daño | Definido en COMBAT-008; contrato neutral e integración pendientes |
| Daño por caída | Definido en COMBAT-008: umbral de 9 m; daño marginal inicial del 1 % de Vitalidad máxima por metro excedente, con crecimiento compuesto del 8 % por metro adicional y peso como único modificador; el daño no se limita al 100 % y alcanza letalidad aproximadamente desde 38 m al peso de referencia |
| Recuperación bajo presión calculada como 10 % de la normal | Resuelta: 10 % de la tasa normal individual (0,5–0,8 %/s); se aplica la curva de Vitalidad aprobada |
| Bloqueo perfecto duplicado en dos resolutores | Resuelto en la arquitectura de coordinación: `CombatImpactResolutionCoordinator` es el punto único; `PerfectDeflectResolver` fue retirado y las pruebas cubren ambas direcciones |
| Bloqueo perfecto aplicable a cualquier ataque | Resuelto: tajos (verticales, horizontales y diagonales) y estocadas; todas las armas |
| Capacidad técnica del defensor altera la redirección | Resuelto: no influye |
| Esquiva con invulnerabilidad | No corresponde al diseño; las colisiones permanecen activas |
| Dirección de esquiva según trayectoria | Definida para tajos verticales, horizontales, diagonales, estocadas, barridos y áreas |
| Respuestas permitidas por ataque | Matriz precisada: esquiva; salto solo ante barridos y tajos horizontales de media/baja altura; bloqueo normal ante tajos con cualquier arma y estocadas con escudo; bloqueo perfecto ante tajos y estocadas con cualquier arma |
| Ataques de área bloqueables o contraatacables | No; deben abandonarse espacialmente |
| Contraataque después de esquivar un golpe vertical | Regla contextual aprobada; integración pendiente |
| Resolución física de hitboxes y trayectorias | Implementación pendiente según auditoría |
| Acciones concurrentes durante esquiva | Se permiten acciones ofensivas compatibles; no se permiten habilidades ni artes de combate, bloqueo ni salto; implementación pendiente |
| Uso de consumibles durante acciones incompatibles | El uso queda bloqueado mientras se ejecuta una acción incompatible; los consumibles tienen animación propia y no se activan instantáneamente al introducir el comando |
| Acciones durante carrera | Se permiten acciones ofensivas, habilidades, artes de combate y consumibles compatibles sin interrumpir automáticamente la carrera |
| Empuje por bloqueo normal durante salto | Definido en COMBAT-006: curva exponencial saturada, normalizada por fuerza del impacto y resistencia estructural del receptor; máximo 2 metros |
| Acciones encadenadas durante salto | Se permiten ataques, bloqueo normal, bloqueo perfecto, habilidades y artes de combate compatibles con el movimiento aéreo, sin cancelar el salto. El contacto con una superficie o el aterrizaje no interrumpe ni modifica por sí mismo la ejecución de una acción que ya esté en curso; tras aterrizar puede iniciarse una nueva acción terrestre mientras la anterior continúa, siempre que ambas sean compatibles según las reglas generales de acciones concurrentes. El bloqueo normal provoca un empuje físico cuya dirección sigue la fuerza del impacto (hacia atrás, lateralmente o hacia delante) y cuya intensidad aumenta con la fuerza del ataque bloqueado; no se ha fijado fórmula ni escala numérica. El bloqueo perfecto desvía el ataque y no provoca ese retroceso. El empuje modifica solo el desplazamiento, sin alterar la orientación del personaje, y se aplica inmediatamente como respuesta puntual, sin fuerza sostenida ni aceleración posterior. El desplazamiento tiene un límite máximo de **2 metros**, incluso cuando la fuerza del ataque produciría un desplazamiento mayor. La conversión de fuerza del impacto a distancia será no lineal y de incrementos decrecientes al aproximarse al máximo de 2 metros. La fórmula y los parámetros siguen pendientes. El empuje puede modificar la trayectoria aérea que el personaje habría seguido normalmente, alterando la posición que alcanzará durante el salto, pero no cancela ni termina el salto: el movimiento aéreo continúa después de aplicar el desplazamiento. Ese cambio de posición puede sacar al personaje de la trayectoria de otro ataque que estuviera a punto de alcanzarlo y evitar ese impacto posterior. También puede desplazarlo accidentalmente hacia un enemigo, acercándolo lo suficiente para quedar dentro del alcance de otro ataque. Ambas consecuencias dependen exclusivamente de la nueva posición y trayectoria resultantes: el empuje no garantiza una ventaja defensiva ni ofensiva. El segundo ataque puede evitarse, alcanzar al personaje o encontrarlo ahora dentro de su alcance, según la geometría y la trayectoria reales. El desplazamiento debe respetar las colisiones físicas con el entorno: no puede atravesar paredes, columnas ni otros obstáculos sólidos; la posición resultante queda limitada por la resolución normal de colisiones del mundo. Al contactar con un obstáculo sólido, el desplazamiento se detiene en el punto de contacto: no hay rebote ni deslizamiento por la superficie, y el desplazamiento restante se descarta. El empuje también puede sacar al personaje de una plataforma si la nueva trayectoria lo lleva más allá de su borde; las consecuencias de la caída siguen las reglas generales del mundo. El uso de objetos consumibles está prohibido |
| Cancelación de acciones del jugador y compromiso enemigo | Regla definida; integración pendiente |
| Ventanas de respuesta de bloqueo normal y perfecto | Velocidad de recuperación de acciones las amplía; sin valores temporales hasta disponer de repertorios simulables |
| Velocidad de ataque y cancelación | Modifica la duración de Startup, Active, Recovery y de las ventanas de cancelación; cancelar solo es posible en Startup y Active, nunca en Recovery |
| Inicio de la acción sustituta tras una cancelación | Debe comenzar en cuanto sea posible mediante una transición fluida y coherente, sin esperas artificiales ni saltos arbitrarios; sin tiempos fijados |

## Protocolo de actualización

Cada nueva decisión se añadirá como una entrada numerada `COMBAT-NNN`, con:

- Estado y fecha.
- Regla aprobada en lenguaje funcional.
- Condiciones y excepciones.
- Consecuencias arquitectónicas.
- Referencia al código/documentación que la implementa, si existe.
- Divergencias resueltas y tareas pendientes.

Una propuesta del asistente nunca se convertirá en decisión aprobada sin confirmación expresa del usuario.

## Decisión COMBAT-008 — Resolución de interacciones físicas y fuentes de efectos

**Estado:** Aprobada por el usuario en esta revisión  
**Fecha:** 2026-12-09

### Alcance

El mecanismo de detección y resolución no se limita a colisiones entre combatientes ni exclusivamente a impactos que causan daño. Debe representar interacciones físicas entre una fuente o fenómeno, un objetivo y las condiciones en las que ocurre la interacción.

Debe contemplar, entre otros casos:

- **Fuentes de daño:** armas cuerpo a cuerpo, proyectiles, explosiones, habilidades, efectos elementales y otras fuentes capaces de dañar.
- **Interacciones de control o movimiento:** empujones, derribos, agarres, interrupciones y efectos que alteren el estado, la acción o el desplazamiento de una entidad, incluso cuando no causen daño directo.
- **Peligros del entorno:** trampas, mecanismos, objetos que caen, superficies peligrosas y estructuras que puedan afectar a una entidad.
- **Caídas:** el sistema debe evaluar el daño producido al aterrizar después de una caída. Existe un límite de altura a partir del cual la caída empieza a causar daño al personaje. La altura de la caída y el impacto al aterrizar deben estar disponibles para la resolución lógica.

### Contrato conceptual

La información neutral que llega al núcleo debe permitir identificar:

1. **Fuente o fenómeno:** qué origina la interacción (arma, proyectil, explosión, habilidad, peligro ambiental, gravedad/caída u otro fenómeno).
2. **Objetivo:** qué entidad resulta afectada o puede resultar afectada.
3. **Interacción o exposición:** qué ocurrió entre ambos, incluyendo el tipo de interacción y los datos espaciales y temporales necesarios.
4. **Contexto relevante:** estado de las entidades y demás condiciones necesarias para validar y resolver el resultado.

La detección de una interacción no implica que deba aplicarse daño automáticamente. El núcleo lógico determina si la interacción es válida y qué consecuencias corresponden: daño, presión de Postura cuando proceda, desplazamiento, derribo, agarre, interrupción, estado u otro efecto definido por las reglas del juego.

### Regla específica de caídas

La caída se trata como un fenómeno ambiental capaz de producir daño, no como un ataque convencional de un combatiente.

- **Umbral:** una caída de hasta **9 metros** no produce daño por altura. El daño comienza cuando la altura de caída supera los 9 metros.
- **Escalado por altura:** una vez superado el umbral, el daño aumenta mediante crecimiento compuesto del 8 % por cada metro adicional. El primer metro sobre el umbral equivale al 1 % de la Vitalidad máxima al peso de referencia.
- **Modificador por peso:** el peso del personaje es el único modificador que puede alterar el daño por caída. A mayor peso, mayor daño; a menor peso, menor daño.
- No se aplican modificadores por atributos, armadura, resistencia, tipo de superficie u otras condiciones dentro de esta regla.

### Modelo cuantitativo inicial

Para convertir la regla de crecimiento compuesto en una fórmula utilizable y fácil de calibrar, se adopta como punto de partida:

\\[
D_V = V_{\\max} \\cdot 0{,}01 \\cdot \\frac{1{,}08^{\\max(0,H-9)}-1}{0{,}08} \\cdot \\frac{W}{W_{ref}}
\\]

Donde:

- \\(D_V\\): daño a Vitalidad causado por la caída.
- \\(V_{\\max}\\): Vitalidad máxima total del personaje.
- \\(H\\): altura vertical de la caída, en metros, medida entre el punto desde el que comienza la caída y el punto de aterrizaje.
- \\(W\\): peso efectivo del personaje en el momento de la caída.
- \\(W_{ref}\\): peso de referencia definido por los datos de balance del personaje/arquetipo; representa el factor de peso neutro y evita que la fórmula dependa de una unidad arbitraria.
- \\(0{,}01\\): daño marginal inicial: el primer metro por encima de 9 m equivale al 1 % de la Vitalidad máxima al peso de referencia. Cada metro adicional incrementa el daño marginal anterior en un 8 % compuesto.
- La fórmula no limita el daño al 100 % de la Vitalidad máxima: superar ese valor activa la regla de muerte permanente por caída.

La fórmula aplica crecimiento compuesto al daño marginal respecto al exceso de altura y conserva una proporcionalidad lineal respecto al peso. Con peso de referencia, una caída de 10 m causa un 1 % de Vitalidad máxima; cada metro adicional aumenta en 8 % el daño marginal del metro anterior. Una caída de 50 m causa aproximadamente un 280,78 % de Vitalidad máxima. Si el peso es un 20 % superior al de referencia, el daño también aumenta un 20 %.

El peso es el único modificador de esta regla. No se aplican ajustes por atributos, armadura, resistencia, tipo de superficie ni otros factores. El daño se resuelve al aterrizar, una sola vez por evento de caída; no se acumula repetidamente durante la caída ni por cada contacto físico intermedio.

### Muerte permanente por caída

Una caída de altura considerable puede matar permanentemente al jugador o a un enemigo. Se considera letal cuando el daño calculado por la fórmula alcanza o supera la Vitalidad máxima total de la entidad:

\\[
D_V \\geq V_{\\max}
\\]

Esta condición se evalúa contra la Vitalidad máxima total, no contra una sola barra ni contra la Vitalidad restante de una fase. Por tanto:

- Las barras múltiples de Vitalidad de enemigos resistentes y jefes no protegen frente a una caída letal.
- La muerte por caída no se limita a agotar una barra ni activa una transición a otra barra o fase.
- La muerte por caída se procesa mediante el mismo sistema y las mismas consecuencias que las demás formas de muerte permanente ya definidas para el juego.
- No introduce un procedimiento especial de muerte, recuperación, resurrección, guardado o continuidad de partida.
- La condición se aplica tanto al jugador como a los enemigos.

Con el peso de referencia, el crecimiento compuesto hace que el daño alcance o supere el 100 % de Vitalidad máxima aproximadamente a partir de 38 m de caída. Un peso superior alcanza ese umbral desde una altura menor; uno inferior, desde una mayor.

La altura exacta de letalidad no es un umbral universal independiente del peso: resulta de la fórmula y del peso efectivo de la entidad.

El daño marginal inicial del 1 %, el crecimiento compuesto del 8 % y el peso de referencia quedan establecidos como valores iniciales de balance, sujetos a calibración mediante pruebas de juego sin cambiar la estructura compuesta aprobada.


### Separación de responsabilidades

El motor anfitrión detecta los hechos físicos y proporciona datos normalizados. El adaptador los traduce a un contrato neutral. El núcleo valida la interacción y resuelve sus consecuencias conforme a las reglas autoritativas del juego. Esta separación se aplica tanto a interacciones dañinas como a las que producen control o desplazamiento sin daño.

Esta decisión define el alcance funcional y el contrato conceptual; no afirma que todos estos casos estén implementados en código.

---

## Principio arquitectónico — separación entre detección física y resolución lógica

**Estado:** Aprobado por el usuario  
**Fecha:** 2026-12-09

### Regla

El núcleo lógico de combate no debe depender de las API, tipos ni implementaciones físicas particulares de un motor gráfico. La detección física y la resolución de las reglas de combate son responsabilidades separadas. El principio cubre tanto fuentes de daño como interacciones físicas sin daño directo y fenómenos ambientales, incluidas las caídas.

El flujo de integración será:

1. **Motor anfitrión:** ejecuta la simulación física y detecta contactos, solapamientos, intersecciones, aterrizajes y demás hechos físicos relevantes.
2. **Adaptador de integración:** traduce los resultados del motor a eventos o datos neutrales de interacción, independientes de Unity, Unreal u otra tecnología concreta.
3. **Núcleo lógico:** valida la interacción frente al estado autoritativo del juego y resuelve sus consecuencias, sean daño, desplazamiento, control u otros efectos.

### Validación dentro del núcleo

Un evento de contacto o interacción recibido desde el motor no equivale automáticamente a un impacto o efecto válido. El núcleo debe comprobar, según corresponda:

- que existe un atacante y un objetivo válidos;
- que el atacante mantiene una acción ofensiva pertinente;
- que el ataque se encuentra dentro de su ventana activa;
- que la geometría y las condiciones del contacto corresponden al ataque declarado;
- que el estado actual de ambos combatientes permite resolver el impacto;
- que el mismo contacto no provoca una aplicación duplicada de sus consecuencias.

La resolución de daño, Postura, bloqueo, esquiva, estados, desplazamientos, derribos, interrupciones, agarres, caídas y demás consecuencias permanece bajo la autoridad de las reglas del núcleo lógico. El motor anfitrión informa de hechos físicos; no decide por sí solo el resultado funcional del combate.

### Geometría y representación

El dominio puede definir volúmenes, trayectorias y relaciones geométricas abstractas suficientes para expresar las reglas y validar resultados. Esas representaciones no obligan al motor anfitrión a utilizar una forma física concreta. Una cápsula puede servir como referencia lógica para representar el espacio ocupado por un combatiente, pero no se establece como requisito universal ni como obligación de implementación física.

La técnica concreta de detección —incluida la detección continua necesaria para no omitir contactos entre muestras temporales— corresponde a la integración física. El núcleo recibe información normalizada suficiente para resolver las reglas sin acoplarse a esa técnica.

### Alcance y separación de responsabilidades

Este principio es reutilizable por el framework multijuegos. Las reglas particulares de Mythical Exodus —compatibilidad de respuestas, ventanas de ataque, daño, Postura, bloqueo perfecto y demás mecánicas— permanecen en este repositorio y no se convierten en políticas universales del framework.

Esta aprobación define la frontera arquitectónica deseada. No afirma que el adaptador, los contratos de eventos ni la integración física estén implementados. Su diseño detallado y su implementación quedan pendientes de la fase técnica.


---

## Decisión COMBAT-009 — Runtime defensivo compartido y comandos de respuesta

**Estado:** Aprobada por aclaración expresa del usuario; especificación funcional consolidada en `docs/shared-defensive-combat-runtime-v1.md`.  
**Fecha:** 2026-12-13

### Decisión

Todas las artes marciales comparten el mismo comportamiento defensivo, interpretación de entradas, validación, evaluación temporal/espacial y resolución. Las diferencias entre disciplinas se limitan a los movimientos/técnicas concretos que materializan cada respuesta y a sus animaciones.

- La **guardia** es la posición natural del personaje durante el combate; no es comando.
- **Bloqueo normal y desvío/bloqueo perfecto** usan una única entrada `Block`, pero no son el mismo resultado:
  - **Bloqueo normal:** mantener `Block` activo para sostener la acción. Solo se resuelve si el ataque admite bloqueo normal y la intercepción es viable.
  - **Desvío/bloqueo perfecto:** activar `Block` en el instante correcto, dentro de la ventana temporal perfecta del ataque. No es un comando independiente ni se obtiene por mantener la entrada.
  - El runtime distingue el flanco de activación del estado mantenido. Una pulsación puntual fuera de la ventana perfecta no se transforma automáticamente en bloqueo sostenido.
  - La compatibilidad del bloqueo normal y perfecto permanece regida por COMBAT-002 y COMBAT-004. En particular, las estocadas admiten bloqueo normal solo con escudo, pero bloqueo perfecto con cualquier arma; los tajos admiten ambos con cualquier arma; barridos y ataques de área no admiten ninguno.
  - Solo el bloqueo perfecto aplica la redirección de fuerza 10/90 de COMBAT-002.
- **Esquiva** es un solo comando con dirección opcional. Sin dirección ejecuta la retirada predefinida; con dirección solicita una trayectoria en esa dirección. La geometría real decide si evita el ataque. No hay invulnerabilidad. Se conservan las velocidades y distancias independientes, reglas de compromiso, cancelación y acciones concurrentes de COMBAT-003.
- **Salto** es un comando independiente. Su elegibilidad se rige por COMBAT-004: barridos y tajos horizontales de media o baja altura, siempre sujetos a que la geometría y el tiempo permitan superar realmente la zona de impacto. No evita ataques de área.
- El **contraataque** no es comando. Es una respuesta contextual automática habilitada por habilidades pasivas desbloqueables en las artes de combate. Solo se ejecuta ante oportunidades declaradas y cuando se cumplen sus condiciones temporales, espaciales y de estado. El caso aprobado de esquivar lateralmente un golpe vertical y atacar durante la recuperación del enemigo no se generaliza a todos los ataques verticales.

### Autoridad y compatibilidad con decisiones anteriores

COMBAT-009 define la capa compartida de entrada y orquestación; no sustituye ni debilita las reglas funcionales anteriores:
- COMBAT-002 sigue siendo autoridad para elegibilidad, distribución 10/90 y coordinación única del bloqueo perfecto.
- COMBAT-003 sigue siendo autoridad para esquiva física sin invulnerabilidad, velocidad/distancia, compromiso, cancelaciones, acciones concurrentes y restricciones de consumibles.
- COMBAT-004 sigue siendo autoridad para la matriz de respuestas permitidas por familia de ataque y para oportunidades contextuales de contraataque.

Si la redacción resumida de COMBAT-009 o del documento de runtime difiere de esos detalles, prevalecen las reglas específicas de COMBAT-002, COMBAT-003 y COMBAT-004. Ninguna modalidad puede sustituirse silenciosamente por otra. Los ataques declaran sus compatibilidades concretas; las referencias por familia no sustituyen los datos de cada movimiento individual.

La disciplina aporta los perfiles cinemáticos/movimientos y animaciones, no una lógica defensiva distinta. El dominio lógico es autoritativo y no depende del motor gráfico. COMBAT-005 conserva la autoridad sobre cancelaciones, compromiso, concurrencia y ventanas de respuesta; COMBAT-006 conserva la fórmula del empuje por bloqueo normal durante el salto. El runtime compartido debe integrar ambas decisiones sin redefinirlas. La especificación no implica que el runtime esté implementado.


---

## Decisión COMBAT-010 — Política de comandos y acciones libres

**Estado:** Aprobada; especificación funcional en `docs/combat-free-action-command-policy-v1.md`. Integración con el scheduler pendiente.  
**Fecha:** 2026-12-14

### Reglas aprobadas

1. **Única cola de entrada:** solo los ataques fuertes y débiles se almacenan en cola. La capacidad es de un ataque pendiente como máximo.
2. **Descarte del ataque pendiente:** se descarta cuando se ejecuta una acción defensiva o un desplazamiento distinto de caminar.
3. **Último comando:** las demás acciones no se acumulan en FIFO; se conserva únicamente el comando más reciente. Las interacciones no combativas siguen esta misma regla.
4. **Caminar:** es un comando direccional continuo e independiente. Permanece activo mientras se mantenga la entrada; direcciones opuestas simultáneas sobre un mismo eje se neutralizan.
5. **Sprint y salto:** son comandos adicionales acoplables al movimiento.
6. **Habilidades especiales:** tienen precedencia sobre los ataques y no pueden cancelarse una vez iniciadas.
7. **Compatibilidad temporal de ataques y desplazamiento:** se permite atacar mientras se camina, corre, salta o se utiliza el gancho, pero el comando de ataque debe introducirse después de que el movimiento correspondiente haya comenzado. Si el ataque estaba pendiente antes de que comience correr/saltar/usar el gancho, se descarta al ejecutarse ese desplazamiento; no se conserva para ejecutarlo durante el movimiento. Para atacar durante él, debe recibirse un nuevo comando de ataque mientras ya está en curso.
8. **Desplazamientos contextuales:** se mantienen las restricciones aprobadas para escalada, sprint lateral/vertical por paredes, gancho, balanceo y estado aéreo, detalladas en la especificación vinculada.

### Autoridad y separación

COMBAT-010 regula la selección y conservación de comandos de entrada. No sustituye el ciclo temporal, las ventanas de cancelación, el compromiso ni la compatibilidad de acciones definidos en COMBAT-005, ni las decisiones defensivas COMBAT-002 a COMBAT-004 y COMBAT-009.

La cola FIFO genérica descrita en la primera versión del scheduler no es la política aprobada para comandos libres del jugador. Debe alinearse la ruta de entrada para que no acumule acciones no combativas y para que los ataques tengan un único espacio pendiente. Los mecanismos internos de planificación del scheduler solo podrán conservarse cuando no contradigan esta política de entrada.

### Aclaración COMBAT-010-A — Reemplazo del ataque pendiente

El espacio de cola contiene únicamente el siguiente ataque pendiente, no el ataque que ya está ejecutándose.

- Cuando el ataque pendiente comienza a ejecutarse, sale de la cola y libera el espacio.
- Mientras ese ataque continúa ejecutándose, el siguiente comando de ataque puede ocupar el espacio liberado.
- Si se introducen más comandos de ataque antes de que termine el ataque activo, cada nuevo comando reemplaza al ataque que estuviera pendiente. Se conserva siempre el último comando de ataque recibido.
- El reemplazo del ataque pendiente no interrumpe ni modifica el ataque que ya está ejecutándose.

Así, el sistema permite un ataque activo y un ataque pendiente como máximo. No permite dos ataques pendientes ni una cadena FIFO de ataques.

### Aclaración COMBAT-010-B — Cancelación del ataque activo

Cuando una acción autorizada cancela el ataque que está ejecutándose, también se descarta el ataque almacenado como pendiente. La secuencia queda completamente vacía:

- El ataque activo se cancela.
- El ataque pendiente, si existe, se elimina y no se ejecuta después.
- El espacio de ataque queda libre para recibir nuevos comandos.

La acción que cancela el ataque debe estar autorizada por las reglas de cancelación y compromiso de COMBAT-005 y por las restricciones contextuales aplicables. Esta aclaración define qué ocurre con la secuencia de ataques una vez que la cancelación es válida; no concede capacidad de cancelación a acciones que no la tengan.

### Aclaración COMBAT-010-C — Acciones no cancelables una vez iniciadas

Una vez que una acción distinta de un ataque comienza a ejecutarse, no puede cancelarse ni sustituirse por otro comando. Los comandos posteriores no interrumpen esa acción; el sistema deberá esperar a que termine para admitir otra acción.

La regla comprende las acciones defensivas, los desplazamientos discretos, las habilidades especiales y las interacciones no combativas. Caminar continúa siendo un comando direccional continuo e independiente.

Los ataques son la excepción: pueden ser cancelados por otra acción cuando la transición esté permitida por las reglas aplicables. Al cancelar el ataque activo, también se descarta el ataque pendiente, de acuerdo con COMBAT-010-B. Esta aclaración no concede a cualquier acción la capacidad de cancelar un ataque; la transición debe estar autorizada por las reglas de combate correspondientes.

### Aclaración COMBAT-010-D — Ataque solicitado durante un desplazamiento compatible

Se confirma la distinción entre un ataque pendiente antes del movimiento y un nuevo comando de ataque recibido durante el movimiento:

- Si el ataque está pendiente antes de que comience un desplazamiento distinto de caminar, se descarta cuando ese desplazamiento se ejecuta.
- No se conserva ese ataque para ejecutarlo automáticamente durante el desplazamiento.
- El jugador puede atacar mientras camina, corre/esprinta, salta o se desplaza mediante el gancho, pero debe introducir el comando de ataque después de que el movimiento correspondiente ya haya comenzado.
- Ese nuevo comando se procesa conforme a la cola de un único ataque pendiente y a las reglas generales de ejecución y reemplazo.

Por tanto, la compatibilidad permite emitir un nuevo comando de ataque durante el movimiento; no constituye una excepción al descarte de ataques pendientes al comenzar el desplazamiento. Las restricciones particulares de otros estados de movimiento siguen vigentes.

### Aclaración COMBAT-010-E — La habilidad especial vacía la cola de ataques

Cuando una habilidad especial comienza a ejecutarse, se descarta el ataque pendiente y se vacía la cola de ataques. El ataque no queda reservado para ejecutarse después de la habilidad.

La habilidad especial conserva su precedencia sobre los ataques y, una vez iniciada, no puede cancelarse. Esta aclaración define el tratamiento de la cola al comenzar la habilidad; no autoriza a cancelar otras acciones activas.

### Aclaración COMBAT-010-F — Prioridad defensiva sobre un ataque pendiente

Si el jugador introduce una acción defensiva cuando un ataque está activo y ese ataque ya salió de su ventana válida de cancelación, el ataque activo continúa hasta completar su ejecución. La acción defensiva queda como siguiente acción prioritaria y el ataque que estuviera pendiente se descarta; no se ejecuta entre el ataque activo y la defensa.

Esta aclaración no amplía las ventanas de cancelación ni concede a la defensa una cancelación que COMBAT-005 no permita. Si la acción defensiva se introduce dentro de una ventana en la que la cancelación sí está autorizada, se aplican las reglas existentes, incluida COMBAT-010-B sobre vaciar la secuencia de ataques al cancelar el ataque activo.

### Estado de las precisiones COMBAT-010-A a COMBAT-010-F

- La interacción entre una habilidad especial y un ataque pendiente está resuelta por COMBAT-010-E: al comenzar la habilidad se descarta el ataque pendiente y se vacía la cola.
- El comportamiento observable del último comando no combativo está resuelto: se conserva un único comando más reciente. La organización técnica interna puede usar canales si mantiene ese mismo resultado.
- Los parámetros y condiciones espaciales concretos que falten para los desplazamientos especiales pertenecen al diseño del movimiento; no son decisiones pendientes de la política de comandos.

La especificación funcional está aprobada. Al 19 de diciembre de 2026, existe una implementación de la política en la rama acumulada de la PR #95 (`1e54bebb`), con pruebas unitarias e integración en el runtime headless y CI completa satisfactoria. La cadena sigue abierta y no está integrada en `main`; además, la cobertura de caminar continuo y de toda la matriz de movimiento contextual sigue pendiente. No debe confundirse la implementación validada en esa rama con la integración definitiva ni con el cierre global del combate lógico.
