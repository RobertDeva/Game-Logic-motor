# Runtime defensivo compartido v1.0

**Estado:** especificación funcional aprobada; implementación pendiente.  
**Ámbito:** todas las artes marciales y armas de Mythical Exodus.  
**Frecuencia lógica:** 60 Hz.  
**Autoridad:** esta especificación consolida las aclaraciones aprobadas más recientes y prevalece sobre interpretaciones anteriores incompatibles.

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

### 3.1 Bloqueo

Existe un único comando `Block`. El jugador no selecciona por separado bloqueo normal o bloqueo perfecto.

El resultado se determina al resolver la solicitud:
- **Bloqueo perfecto:** la solicitud se ejecuta dentro de la ventana temporal válida para ese ataque y cumple las condiciones de elegibilidad y contacto.
- **Bloqueo normal:** la solicitud llega fuera de la ventana perfecta, pero todavía permite una intercepción válida y el ataque admite bloqueo normal.
- **Bloqueo fallido:** la solicitud llega demasiado tarde, no existe geometría/pose viable, el ataque no admite bloqueo o no se produce contacto válido.

La ventana perfecta pertenece a la definición/ejecución del ataque y al sistema temporal de acciones; no se inventa una amplitud universal en este documento. La comprobación temporal no sustituye las comprobaciones de elegibilidad y contacto.

El bloqueo perfecto conserva la mecánica de redirección y distribución definida en COMBAT-002. Este documento no modifica su reparto de resonancia, clases compatibles ni punto único de coordinación en `CombatImpactResolutionCoordinator`.

### 3.2 Desvío

`Deflect` es un comando independiente de bloqueo. Solicita una técnica que cambie la trayectoria del ataque, en lugar de detenerlo mediante una intercepción de bloqueo.

No es una respuesta universal: solo puede ejecutarse cuando la definición del ataque permite el desvío y el estado/pose actual permite realizar el movimiento correspondiente. El runtime comprueba la geometría, el tiempo, el contacto y la trayectoria resultante. Un comando de desvío no concede invulnerabilidad ni garantiza que el ataque pierda contacto.

La técnica concreta y su animación proceden del repertorio de la disciplina equipada. La elegibilidad y la resolución son comunes.

### 3.3 Esquiva

Existe un único comando `Dodge`, con una dirección opcional:
- **Sin dirección:** ejecuta la retirada mediante la trayectoria predefinida de retirada asociada al movimiento disponible.
- **Con dirección:** ejecuta una esquiva hacia la dirección solicitada; el runtime evalúa y materializa una trayectoria viable en esa dirección.

La retirada no es otro comando ni otra familia de acción. Es la modalidad de esquiva que se utiliza cuando no se proporciona dirección.

La dirección solicitada no garantiza que el personaje evite el ataque. La colisión se evalúa contra la trayectoria real del personaje y la geometría activa del ataque. La esquiva nunca concede invulnerabilidad ni frames de invulnerabilidad. Se mantienen las reglas de velocidad y distancia de esquiva como magnitudes independientes, así como las reglas existentes de compromiso, cancelación y acciones concurrentes.

### 3.4 Salto

`Jump` es un comando independiente. Solo evita el ataque cuando la geometría, altura, trayectoria y tiempo permiten que el volumen del personaje abandone la zona de impacto. No concede invulnerabilidad.

La elegibilidad concreta por ataque se conserva en los metadatos/reglas de ese ataque y en la matriz funcional aprobada.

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

1. Recibir el estado autoritativo del combatiente, la definición del ataque entrante y el comando defensivo (incluida la dirección opcional de esquiva).
2. Consultar los metadatos del ataque para obtener respuestas permitidas, ventanas temporales, geometría, altura, alcance y condiciones.
3. Leer la pose/guardia natural actual, orientación, posición, arma equipada, movimiento y fase de acción del defensor.
4. Validar que la acción solicitada puede iniciarse desde el estado actual y que existe tiempo suficiente para ejecutarla.
5. Resolver el movimiento concreto de la disciplina equipada a través de su definición de movimiento; la disciplina no cambia las reglas de elegibilidad.
6. Evaluar trayectorias y volúmenes de colisión de forma continua/swept a 60 Hz, evitando tunneling entre ticks.
7. Determinar el resultado: bloqueo perfecto, bloqueo normal, bloqueo fallido, desvío efectivo/fallido, esquiva efectiva/impacto, salto efectivo/impacto o ausencia de contacto.
8. Si se abre una oportunidad de contraataque, comprobar que la pasiva está desbloqueada y que se cumplen todas sus condiciones. Si se cumplen, iniciar automáticamente la acción contextual.
9. Entregar al coordinador central de impactos un único resultado autoritativo, sin recalcular la elegibilidad ni aplicar dos veces el mismo impacto.

No se permite sustituir silenciosamente un comando por otro. Por ejemplo, si se solicita desvío y no es viable, el motor no debe ejecutar una esquiva o un bloqueo alternativo sin una nueva entrada del jugador.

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

- `DefensiveCommand`: `Block`, `Deflect`, `Dodge`, `Jump`.
- `DodgeInput`: dirección opcional; ausencia significa retirada predefinida.
- `IncomingAttackContext`: identidad del ataque, clase, trayectoria, alcance, altura, hit volumes, ventanas, compatibilidades y fase.
- `DefenderCombatSnapshot`: pose/guardia natural, orientación, posición, arma/escudo, acción/fase actual, movilidad y habilidades pasivas desbloqueadas.
- `DefensiveMovementDefinition`: movimiento concreto asociado a un comando para una disciplina, con fases, trayectoria, ventanas y transiciones.
- `DefensiveResolution`: comando solicitado, movimiento ejecutado, resultado, contacto, instante de resolución y consecuencias.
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
- desvío confirmado;
- desvío fallido;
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
- La diferencia entre disciplinas se limita al movimiento/animación definido y no altera elegibilidad o reglas compartidas.
- Bloqueo perfecto y bloqueo normal provienen del mismo comando y se separan exclusivamente por ventana y validez contextual.
- Bloqueo tardío, ataque incompatible y pose inviable no producen bloqueo perfecto.
- Desvío no se ejecuta si el ataque no lo permite o la trayectoria no es viable.
- Esquiva sin dirección selecciona retirada; con dirección conserva la dirección solicitada y evalúa su trayectoria real.
- Una esquiva que atraviesa una hitbox activa recibe el impacto; no existen i-frames.
- Salto solo evita ataques compatibles cuando el volumen del personaje supera realmente la zona de impacto.
- La guardia natural se consulta como estado y no puede invocarse como comando.
- El contraataque no se ejecuta sin pasiva desbloqueada, oportunidad válida y condiciones espaciales/temporales satisfechas.
- Una oportunidad pasiva no duplica ni reaplica el impacto original.
- Los casos de límite entre ticks se resuelven determinísticamente y sin tunneling.
- No se introduce consumo de stamina.

## 10. Límites de esta especificación

Este documento define el comportamiento funcional y los contratos necesarios; no afirma que el scheduler, las colisiones, las animaciones o el runtime defensivo estén implementados. La integración con `CombatImpactResolutionCoordinator` debe preservar COMBAT-002 y el flujo único de resolución. Los valores concretos de ventanas y balance solo pueden establecerse mediante decisiones de diseño y contenido aprobadas, no por inferencia de esta especificación.
