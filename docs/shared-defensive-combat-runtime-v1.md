# Runtime defensivo compartido v1.0

**Estado:** especificación funcional aprobada; implementación parcial. La interpretación de entrada `Block` y el scheduler temporal de acciones están implementados por separado. La integración entre ambos, la geometría física, la resolución espacial de esquiva/salto, COMBAT-006 y los contraataques contextuales siguen pendientes.  
**Ámbito:** todas las artes marciales y armas de Mythical Exodus.  
**Frecuencia lógica:** 60 Hz.  
**Autoridad:** esta especificación define la orquestación compartida. COMBAT-002, COMBAT-003, COMBAT-004, COMBAT-005 y COMBAT-006 conservan la autoridad sobre sus reglas funcionales específicas; este documento las integra sin sustituirlas.

## 1. Principio arquitectónico

El comportamiento defensivo es un subsistema común del runtime de combate. No se implementa un selector de defensa distinto para cada arte marcial ni se duplican sus reglas.

Todas las disciplinas comparten:
- los mismos comandos de defensa;
- las mismas reglas para interpretar entradas;
- los mismos criterios de elegibilidad, tiempo y viabilidad;
- la misma evaluación espacial y resolución de resultados;
- el mismo sistema de oportunidades de contraataque y desbloqueos pasivos.

La disciplina equipada aporta el movimiento/técnica concreta que materializa la respuesta y su correspondencia con la animación del cliente. Por tanto, cambian los movimientos y las animaciones, no las reglas funcionales de defensa.

El dominio lógico determina qué acción se ejecuta, sus fases, trayectoria y resultado. El cliente visual reproduce la animación asociada; no decide la validez de la defensa ni aplica invulnerabilidad.

## 2. Guardia: postura natural, no comando

La guardia no es una entrada ni una acción solicitada por el jugador. Es la posición natural de combate que mantiene el personaje cuando no está comprometido con otra acción.

La pose/guardia actual forma parte del estado del combatiente y sirve como contexto para evaluar la siguiente acción. Las transiciones entre movimientos pueden cambiar la posición de combate de manera natural.

No debe existir un comando independiente `Guard` ni una acción universal de mantener guardia. Tampoco debe confundirse la postura natural con el comando de bloqueo.

## 3. Comandos defensivos

### 3.1 Bloqueo y desvío

Existe un único comando de entrada, `Block`, con dos formas de ejecución claramente diferenciadas:

- **Bloqueo sostenido:** mantener `Block` activo para adoptar y conservar la acción de bloqueo. Si el ataque alcanza al defensor mientras el bloqueo es viable y el ataque admite bloqueo normal, se resuelve un bloqueo normal.
- **Desvío (bloqueo perfecto):** activar `Block` mediante una pulsación precisa en el instante correspondiente a la ventana de bloqueo perfecto del ataque. Esta ejecución puntual produce el desvío de la fuerza del ataque conforme a COMBAT-002, siempre que se cumplan la compatibilidad del ataque, la ventana temporal y las condiciones reales de contacto/intercepción. La pose natural se consulta como contexto del movimiento, pero no introduce una comprobación de capacidad técnica del defensor ni modifica la distribución de COMBAT-002.

Por tanto, el desvío no es un comando independiente ni se obtiene simplemente por mantener el bloqueo. Es la ejecución temporalmente precisa del comando `Block`. El bloqueo sostenido y el desvío son modalidades de entrada distintas y producen resultados defensivos distintos.

El runtime debe distinguir entre el estado mantenido de la entrada y el instante de activación (flanco de pulsación). La ventana perfecta se evalúa respecto al instante de activación, no por el mero hecho de que la entrada continúe mantenida. Si la activación puntual queda fuera de la ventana perfecta, no se convierte automáticamente en un desvío: podrá resolverse como bloqueo normal únicamente si la entrada mantiene el bloqueo y todavía existe una intercepción viable.

El bloqueo perfecto conserva la mecánica de redirección y distribución definida en COMBAT-002. Este documento no modifica su reparto de resonancia, clases compatibles ni punto único de coordinación en `CombatImpactResolutionCoordinator`.

La elegibilidad de bloqueo normal y perfecto se rige por la matriz de COMBAT-004, que esta especificación reproduce para hacer explícito el contrato del runtime. No se puede inferir compatibilidad únicamente de la familia genérica del comando:

| Familia de ataque | Bloqueo normal | Bloqueo perfecto / desvío |
|---|---|---|
| Tajo vertical | Sí, con cualquier arma | Sí, con cualquier arma |
| Tajo horizontal | Sí, con cualquier arma | Sí, con cualquier arma |
| Tajo diagonal | Sí, con cualquier arma | Sí, con cualquier arma |
| Estocada | Solo con escudo | Sí, con cualquier arma |
| Barrido | No | No |
| Ataque de área | No | No |

La compatibilidad del bloqueo perfecto incluye tajos y estocadas, independientemente de que el tajo sea vertical, horizontal o diagonal. Su peso o fuerza no lo excluye por sí solo. No admite barridos, agarres ni ataques de área. Para el bloqueo normal, la estocada exige escudo; los tajos admiten cualquier arma. La tabla no autoriza el bloqueo normal contra agarres: su elegibilidad debe declararse explícitamente en los datos del ataque y no se debe inferir por analogía.

El bloqueo normal detiene o amortigua el impacto conforme al sistema de impacto y resonancia aplicable; no activa la redirección 10/90 de COMBAT-002. Esa distribución pertenece exclusivamente al bloqueo perfecto.

### 3.2 Esquiva

Existe un único comando `Dodge`, con una dirección opcional:
- **Sin dirección:** ejecuta la retirada mediante la trayectoria predefinida de retirada asociada al movimiento disponible.
- **Con dirección:** ejecuta una esquiva hacia la dirección solicitada; el runtime evalúa y materializa una trayectoria viable en esa dirección.

La retirada no es otro comando ni otra familia de acción. Es la modalidad de esquiva que se utiliza cuando no se proporciona dirección.

La dirección solicitada no garantiza que el personaje evite el ataque. La colisión se evalúa contra la trayectoria real del personaje y la geometría activa del ataque. La esquiva nunca concede invulnerabilidad ni frames de invulnerabilidad. Se mantienen las reglas de velocidad y distancia de esquiva como magnitudes independientes: la velocidad determina la rapidez de ejecución y la distancia determina el espacio recorrido; no se combinan en una sola magnitud.

Las respuestas espaciales de referencia de COMBAT-003/004 son:
- Tajo vertical: esquiva lateral.
- Tajo horizontal: retroceso para salir del alcance lateral del arma.
- Tajo diagonal: desplazamiento hacia el lado desde el que se origina el movimiento del arma.
- Estocada: esquiva lateral.
- Barrido: salto o retroceso, según la geometría y la viabilidad.
- Área circular: salida por la dirección viable más cercana.
- Área direccional: abandonar la zona de afectación.

Son referencias, no resultados garantizados. En especial, para un ataque de área la salida óptima puede ser lateral, diagonal o incluso hacia delante si esa trayectoria permite abandonar antes el volumen efectivo. El runtime debe evaluar la geometría real y el tiempo de salida.

Se conserva el compromiso especial de la esquiva: no puede cancelarse para sustituirla por otra acción; durante su animación pueden coexistir acciones ofensivas compatibles sin cancelar su desplazamiento. No se puede bloquear ni saltar durante ella. Tampoco se permiten habilidades, artes de combate ni consumibles durante la esquiva. Los consumibles requieren su propia animación y no pueden solaparse con acciones ofensivas o defensivas incompatibles; la excepción aprobada es su uso durante la carrera cuando la combinación sea compatible.

### 3.3 Salto

`Jump` es un comando independiente. Solo evita el ataque cuando la geometría, altura, trayectoria y tiempo permiten que el volumen del personaje abandone la zona de impacto. No concede invulnerabilidad. Su elegibilidad concreta se rige por COMBAT-004:

| Familia de ataque | Salto permitido |
|---|---|
| Tajo vertical | No por defecto |
| Tajo horizontal | Solo si es de media o baja altura |
| Tajo diagonal | No por defecto |
| Estocada | No |
| Barrido | Sí |
| Ataque de área | No; debe abandonarse la zona efectiva |

La matriz expresa permiso, no éxito automático. El volumen del personaje debe superar realmente la zona de impacto antes del contacto. La elegibilidad concreta por ataque se conserva en los metadatos/reglas de ese ataque y en la matriz funcional aprobada.


#### Acciones concurrentes durante el salto y empuje por bloqueo normal

El salto no se cancela ni se reemplaza automáticamente por el inicio de una acción concurrente compatible. Durante el salto se permiten expresamente ataques, bloqueo normal, bloqueo perfecto, habilidades y artes de combate compatibles con el movimiento aéreo. El uso de consumibles está prohibido.

El aterrizaje o el contacto con una superficie no interrumpe, cancela ni modifica por sí mismo una acción ya iniciada durante el salto. Después de aterrizar puede iniciarse una acción terrestre mientras la acción aérea anterior continúa, siempre que ambas sean compatibles; si no lo son, la nueva acción espera a que termine la anterior.

Cuando se ejecuta un **bloqueo normal durante el salto**, el impacto aplica un empuje físico puntual porque el personaje carece de una base de apoyo estable. La dirección sigue la fuerza del impacto; la distancia depende de la fuerza del impacto y de la resistencia estructural efectiva del receptor. El empuje modifica el desplazamiento, no la orientación, y no cancela ni termina el salto. No mantiene una fuerza ni aceleración posterior.

La distancia se calcula con la fórmula aprobada en COMBAT-006:

\\[
D=2\\left(1-e^{-2{,}5\\cdot\\frac{I}{I+R}}\\right)
\\]

Donde \\(D\\) es la distancia en metros, \\(I\\) la magnitud de la fuerza del impacto y \\(R\\) la resistencia estructural efectiva del receptor, en escala compatible y con \\(R>0\\). La distancia máxima es 2 metros. La curva tiene incrementos decrecientes; con \\(I=R\\), el desplazamiento es aproximadamente 1,43 metros.

El empuje respeta las colisiones del entorno. Ante un obstáculo sólido se detiene en el punto de contacto y descarta el desplazamiento restante, sin rebote ni deslizamiento. Puede alterar la trayectoria aérea, sacar al personaje de una plataforma o modificar su exposición a ataques posteriores. No garantiza una ventaja. **El bloqueo perfecto no produce este empuje.**



## 3.5 Ciclo de vida, cancelaciones y compromiso de acciones

La interpretación defensiva se integra con el ciclo de vida general de acciones y no crea un sistema de cancelación paralelo.

- El jugador puede cancelar una acción e iniciar una respuesta permitida, por ejemplo: atacar → bloquear/bloqueo perfecto/esquivar/saltar; bloquear → atacar; bloqueo perfecto → contraatacar; saltar → atacar; carrera → esquivar/bloquear.
- Estas transiciones son ejemplos de flexibilidad, no permisos universales en cualquier instante. Cada acción declara sus ventanas y transiciones válidas.
- La cancelación solo puede ocurrir durante `Startup` o `Active`, dentro de una ventana declarada. Nunca durante `Recovery`.
- Si se cancela un ataque durante `Active`, la interrupción es inmediata y su hitbox ofensiva se desactiva en ese mismo instante.
- La acción sustituta comienza en el primer momento en que la transición pueda ejecutarse de forma fluida y coherente, sin espera fija ni demora artificial. No hereda el impulso ni componentes de movimiento de la acción cancelada.
- La velocidad de ataque modifica la duración de `Startup`, `Active`, `Recovery` y las ventanas de cancelación que existan en `Startup` y `Active`.
- La velocidad de recuperación de acciones amplía las ventanas para introducir los comandos de bloqueo normal y bloqueo perfecto. No alarga la animación de bloqueo ni retrasa el ataque enemigo. No se fijan valores universales: dependen de los movimientos y se calibrarán con repertorios simulables.
- La velocidad de esquiva conserva su función de COMBAT-003 y no modifica las ventanas de bloqueo.
- Los enemigos no pueden cancelar libremente ataques ya iniciados para bloquear, esquivar o cambiar instantáneamente de respuesta; conservan el compromiso propio del movimiento.

**Excepciones de concurrencia:**

- **Esquiva:** no puede cancelarse ni reemplazarse. Puede coexistir con acciones ofensivas compatibles, pero no con bloqueo, salto, habilidades, artes de combate ni consumibles. La acción concurrente no cancela el desplazamiento.
- **Salto:** puede coexistir con ataques, bloqueos normal/perfecto, habilidades y artes de combate compatibles. El aterrizaje no cancela una acción en curso. Consumibles prohibidos.
- **Carrera:** puede coexistir con acciones ofensivas, habilidades, artes de combate y consumibles compatibles sin interrumpir automáticamente el desplazamiento.
- **Consumibles:** requieren su propia animación; no se solapan con acciones ofensivas/defensivas incompatibles. La excepción aprobada es la carrera cuando la combinación sea compatible.

La validación de una solicitud no sustituye la máquina temporal de acciones. El runtime debe representar acción actual, fase, tiempo transcurrido, ventanas de cancelación, transiciones permitidas, acciones concurrentes, incompatibilidades y compromiso obligatorio.


## 4. Contraataques contextuales como habilidades pasivas

El contraataque no es un comando defensivo y el jugador no lo solicita mediante una entrada independiente.

Los contraataques contextuales son **habilidades pasivas desbloqueables dentro de las artes de combate**. Una vez desbloqueada la habilidad, el runtime detecta automáticamente las oportunidades declaradas y ejecuta la respuesta cuando se cumplen sus condiciones.

Cada oportunidad debe estar definida por condiciones verificables, por ejemplo:
- clase o identificador del ataque que abre la oportunidad;
- respuesta defensiva previa requerida (si existe);
- confirmación de que la defensa tuvo éxito físico;
- fase de compromiso/recuperación del atacante;
- intervalo temporal en el que la oportunidad permanece abierta;
- alcance, orientación y geometría necesarios para alcanzar al objetivo;
- habilidad pasiva desbloqueada y disponible;
- compatibilidad con la acción actual del jugador.

El ejemplo ya aprobado de esquivar lateralmente un golpe vertical y atacar durante la recuperación del enemigo es una oportunidad contextual de este tipo. No se generaliza a todos los ataques verticales: cada oportunidad debe declararse para los movimientos que la admitan.

La habilidad pasiva habilita la oportunidad; no garantiza el impacto. El runtime sigue validando alcance, trayectoria, contacto, estado del objetivo y ventana de ejecución. El multiplicador de contraataque solo se comunica al resolvedor de impactos después de que el runtime confirme el contraataque.

## 5. Flujo común de resolución

El runtime debe ejecutar un flujo determinista equivalente a:

1. Recibir el estado autoritativo del combatiente, la definición del ataque entrante y la entrada defensiva. Para `Block`, registrar tanto el flanco de activación como el estado mantenido; para `Dodge`, la dirección opcional.
2. Consultar los metadatos del ataque para obtener respuestas permitidas, ventanas temporales, geometría, altura, alcance y condiciones. La elegibilidad concreta debe respetar la matriz de COMBAT-004 y las reglas específicas de COMBAT-002/003.
3. Leer la pose/guardia natural actual, orientación, posición, arma equipada, movimiento y fase de acción del defensor.
4. Validar que la acción solicitada puede iniciarse desde el estado actual y que existe tiempo suficiente para ejecutarla.
5. Resolver el movimiento concreto de la disciplina equipada a través de su definición de movimiento; la disciplina no cambia las reglas de elegibilidad.
6. Evaluar trayectorias y volúmenes de colisión de forma continua/swept a 60 Hz, evitando tunneling entre ticks.
7. Determinar el resultado: bloqueo perfecto/desvío, bloqueo normal, bloqueo fallido, esquiva efectiva/impacto, salto efectivo/impacto o ausencia de contacto. Si el ataque no admite la respuesta solicitada, rechazar esa respuesta sin sustituirla por otra.
8. Si se abre una oportunidad de contraataque, comprobar que la pasiva está desbloqueada y que se cumplen todas sus condiciones. Si se cumplen, iniciar automáticamente la acción contextual.
9. Entregar al coordinador central de impactos un único resultado autoritativo, sin recalcular la elegibilidad ni aplicar dos veces el mismo impacto.

No se permite sustituir silenciosamente una modalidad de entrada por otra. Una pulsación puntual de `Block` que no cumple la ventana perfecta no debe convertirse por sí sola en un bloqueo sostenido; el bloqueo normal requiere que la entrada de bloqueo se mantenga activa. El motor tampoco debe ejecutar una esquiva o un salto alternativo sin una nueva entrada del jugador.

## 6. Separación entre reglas comunes y repertorio marcial

El subsistema compartido define comandos, validación, ventanas, colisiones, resultados y oportunidades pasivas.

Cada arte marcial/arma define únicamente:
- movimientos defensivos que materializan cada comando;
- poses iniciales/finales y transiciones válidas;
- trayectorias de raíz y del arma/escudo;
- perfiles temporales y fases del movimiento;
- identificadores de animación para el cliente;
- movimientos específicos que pueden ejecutar las habilidades pasivas de contraataque.

No se deben duplicar en cada arte marcial:
- la interpretación de los comandos;
- la fórmula de ventana de bloqueo perfecto;
- las reglas de elegibilidad de los ataques;
- la evaluación geométrica de colisiones;
- la clasificación de resultados;
- el sistema de desbloqueo/activación de pasivas.

Una misma situación funcional debe resolverse con las mismas reglas independientemente de la disciplina. La diferencia visible y cinemática procede del movimiento seleccionado en el repertorio de esa disciplina.

## 7. Contratos lógicos que deberá representar la implementación

Los nombres son conceptuales y no obligan a adoptar literalmente estos tipos:

- `DefensiveCommand`: `Block`, `Dodge`, `Jump`. Para `Block`, el contrato de entrada debe distinguir activación puntual (flanco de pulsación) y mantenimiento (estado sostenido); el desvío no es un comando.
- `DodgeInput`: dirección opcional; ausencia significa retirada predefinida.
- `IncomingAttackContext`: identidad del ataque, clase, trayectoria, alcance, altura, hit volumes, ventanas, compatibilidades independientes para bloqueo normal, bloqueo perfecto, esquiva y salto, y fase.
- `DefenderCombatSnapshot`: pose/guardia natural, orientación, posición, arma/escudo, acción/fase actual, movilidad y habilidades pasivas desbloqueadas.
- `DefensiveMovementDefinition`: movimiento concreto asociado a un comando para una disciplina, con fases, trayectoria, ventanas y transiciones.
- `DefensiveResolution`: comando solicitado, modalidad de entrada (activación puntual o mantenimiento), movimiento ejecutado, resultado, contacto, instante de resolución y consecuencias.
- `CounterOpportunityDefinition`: condiciones de apertura, pasiva requerida, ventana, alcance y acción contextual.
- `CounterOpportunityResult`: oportunidad detectada, elegibilidad y confirmación de ejecución.

Todos los contratos deben ser deterministas, inmutables en sus límites de dominio y libres de dependencias de motores gráficos. La simulación mantiene el tick lógico de 60 Hz y no introduce coste de stamina.

## 8. Estados de resultado mínimos

La implementación debe distinguir, al menos:
- comando rechazado por estado/precondición;
- comando aceptado y movimiento iniciado;
- bloqueo perfecto confirmado;
- bloqueo normal confirmado;
- bloqueo fallido;
- esquiva que evita el ataque;
- esquiva que no evita el ataque;
- salto que evita el ataque;
- salto que no evita el ataque;
- oportunidad pasiva de contraataque abierta;
- contraataque pasivo ejecutado;
- oportunidad perdida/no elegible.

Un movimiento defensivo iniciado no equivale a una defensa exitosa. El éxito se decide por tiempo, geometría y contacto reales.

## 9. Pruebas requeridas antes de considerar el runtime implementado

- El mismo ataque y estado producen la misma resolución en todas las disciplinas cuando sus perfiles cinemáticos equivalentes son idénticos.
- La matriz de COMBAT-004 se cumple: tajos verticales/horizontales/diagonales bloqueables normalmente y perfectamente con cualquier arma; estocadas bloqueables normalmente solo con escudo y perfectamente con cualquier arma; barridos y áreas no bloqueables; salto solo contra barridos y tajos horizontales de media/baja altura.
- Agarres y áreas nunca activan bloqueo perfecto; el bloqueo normal contra agarres no se infiere por analogía y requiere autorización explícita en los datos del ataque.
- La velocidad de recuperación de acciones amplía las ventanas de entrada de bloqueo normal/perfecto; la velocidad de esquiva no las modifica.
- Las cancelaciones se aceptan solo en ventanas declaradas de Startup/Active y se rechazan en Recovery; cancelar Active desactiva inmediatamente la hitbox ofensiva.
- Los enemigos no cancelan libremente acciones comprometidas.
- Las acciones concurrentes durante esquiva, salto y carrera respetan las excepciones de COMBAT-003/005.
- El bloqueo normal durante el salto aplica el empuje de COMBAT-006, con máximo de 2 m, sin alterar orientación ni cancelar el salto; el bloqueo perfecto no aplica empuje.
- La diferencia entre disciplinas se limita al movimiento/animación definido y no altera elegibilidad o reglas compartidas.
- El bloqueo sostenido produce bloqueo normal cuando es viable; la activación puntual de `Block` dentro de la ventana perfecta produce bloqueo perfecto/desvío.
- Una activación puntual fuera de la ventana perfecta no se transforma automáticamente en bloqueo sostenido.
- Mantener `Block` no produce bloqueo perfecto por el mero hecho de que el ataque coincida después con la ventana perfecta.
- Bloqueo tardío, ataque incompatible y pose inviable no producen bloqueo perfecto.
- El desvío/bloqueo perfecto no se produce si la activación puntual queda fuera de la ventana, el ataque no es compatible o las condiciones espaciales/de contacto no son viables.
- Esquiva sin dirección selecciona retirada; con dirección conserva la dirección solicitada y evalúa su trayectoria real.
- Una esquiva que atraviesa una hitbox activa recibe el impacto; no existen i-frames.
- Salto solo evita ataques compatibles cuando el volumen del personaje supera realmente la zona de impacto.
- La guardia natural se consulta como estado y no puede invocarse como comando.
- El contraataque no se ejecuta sin pasiva desbloqueada, oportunidad válida y condiciones espaciales/temporales satisfechas.
- Una oportunidad pasiva no duplica ni reaplica el impacto original.
- Los casos de límite entre ticks se resuelven determinísticamente y sin tunneling.
- No se introduce consumo de stamina.

## 10. Estado de implementación y límites

Componentes ya implementados:
- `CombatBlockInputInterpreter` distingue el flanco de activación de `Block`, su estado mantenido y la activación dentro de una ventana perfecta expresada en ticks.
- `CombatDefenseResponseResolver` selecciona bloqueo normal, bloqueo perfecto o ausencia de respuesta efectiva según intent, fase suministrada, ataque y equipo.
- `CombatActionTimelineDefinition` y `CombatActionExecution` representan fases y ventanas temporales.
- `CombatEncounterActionScheduler` coordina acciones por encuentro, concurrencia declarada, colas y cancelaciones explícitas.
- `HeadlessCombatRuntime` integra el scheduler en un reloj común y valida impactos programados contra la ventana activa de hitbox.

Estos componentes todavía no forman un flujo defensivo de extremo a extremo. El interpretador/resolver de `Block` no está conectado a las solicitudes del scheduler; la ruta programada valida tiempo y propiedad, pero no contacto geométrico. No se implementan todavía movimiento raíz, hitboxes físicas, colisiones, esquiva/salto espaciales, empuje COMBAT-006 ni activación de contraataques contextuales.

Este documento sigue definiendo el comportamiento funcional y los contratos necesarios; no afirma que el runtime defensivo completo esté implementado. La integración con `CombatImpactResolutionCoordinator` debe preservar COMBAT-002 y el flujo único de resolución. Los valores concretos de ventanas y balance solo pueden establecerse mediante decisiones de diseño y contenido aprobadas, no por inferencia de esta especificación. COMBAT-005 y COMBAT-006 son también autoridades funcionales: este runtime no debe omitir las reglas de cancelación/compromiso, concurrencia ni el empuje del bloqueo normal durante el salto.
