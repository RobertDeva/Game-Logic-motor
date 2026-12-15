# Sistema de comandos y acciones libres — Mythical Exodus v1

**Estado:** especificación funcional aprobada; integración con el scheduler pendiente de alineación.  
**Fecha:** 2026-12-14  
**Ámbito:** interpretación y gestión de comandos del jugador para acciones libres, movimiento, combate e interacciones.  
**Autoridad:** decisiones expresas del usuario registradas en esta especificación y en el registro general de combate. No declara por sí sola que el comportamiento esté implementado.

## 1. Objetivo

Definir cómo el sistema recibe, conserva, sustituye, descarta y ejecuta los comandos del jugador. La regla central es que **no todas las acciones utilizan una cola**:

- Los ataques fuertes y débiles son las únicas acciones que se almacenan en una cola de entrada.
- Las demás acciones no se acumulan en FIFO: se conserva el comando más reciente, con el tratamiento continuo e independiente de caminar.
- Las habilidades especiales tienen precedencia sobre los ataques y, una vez iniciadas, no pueden cancelarse.
- Las interacciones no combativas siguen el mismo mecanismo de selección de comando que las demás acciones no combativas.

Esta política de entrada no elimina las reglas temporales de ejecución, cancelación, compromiso y concurrencia definidas en COMBAT-005 ni las compatibilidades concretas de cada movimiento.

## 2. Vocabulario y separación de capas

Para evitar confundir una entrada con una acción que ya está ejecutándose:

- **Comando:** intención recibida del jugador (por ejemplo, atacar, bloquear, interactuar o moverse).
- **Comando vigente:** último comando conservado por la política de selección para una categoría que no usa cola.
- **Ataque pendiente:** único ataque fuerte o débil almacenado, si existe.
- **Acción activa:** ejecución que ya comenzó y avanza según su propia línea temporal.
- **Acción concurrente:** acción que puede ejecutarse junto a otra activa cuando ambas reglas lo permiten.
- **Cancelación/reemplazo:** interrupción válida de una acción activa para comenzar otra, únicamente cuando las reglas de esa acción y sus ventanas lo permiten.

La política de comandos decide qué solicitud permanece disponible. El scheduler decide cuándo puede comenzar y cómo avanza una acción aceptada. Recibir un comando nuevo no cancela automáticamente una acción activa. Una vez iniciadas, las acciones distintas de los ataques no pueden cancelarse ni sustituirse por otro comando. Los ataques constituyen la excepción: pueden ser cancelados por otra acción cuando la transición esté permitida por las reglas aplicables; al cancelarse, también se descarta el ataque pendiente.

## 3. Política de almacenamiento de comandos

### 3.1 Ataques: única cola de entrada

Solo los ataques fuertes y débiles se almacenan en cola.

- La cola tiene capacidad máxima de **un ataque pendiente**.
- Nunca puede haber dos ataques pendientes simultáneamente.
- La cola mantiene como máximo un ataque **pendiente**, separado del ataque que ya está ejecutándose.
- Cuando el ataque pendiente comienza a ejecutarse, sale inmediatamente de la cola y libera su único espacio.
- Mientras ese ataque se ejecuta, el espacio liberado puede almacenar el siguiente comando de ataque.
- Si llegan nuevos comandos de ataque mientras el ataque actual sigue ejecutándose y ya existe otro ataque pendiente, el pendiente se sustituye por el comando de ataque más reciente.
- Por tanto, puede coexistir un ataque en ejecución y un único ataque pendiente; nunca se acumulan varios ataques pendientes.
- La sustitución afecta únicamente al ataque pendiente. No cancela ni reemplaza el ataque que ya está ejecutándose.
- El ataque pendiente se descarta si se ejecuta una acción defensiva.
- El ataque pendiente también se descarta si se ejecuta una acción de desplazamiento distinta de caminar.

La regla de descarte se refiere a la ejecución de la acción defensiva o de desplazamiento, no simplemente a que se haya recibido su comando.

### 3.1.1 Cancelación del ataque activo y vaciado de la cola

Cuando otra acción cancela el ataque que está ejecutándose, el sistema debe descartar también el ataque que estuviera almacenado como pendiente.

- Se cancela el ataque activo.
- Se elimina el ataque pendiente, si existe.
- La cola queda vacía y disponible para recibir nuevos comandos de ataque.
- No se ejecuta automáticamente el ataque que estaba pendiente después de la cancelación.
- Esta regla no convierte la cancelación en una acción universal: la acción que provoca la cancelación debe estar autorizada para interrumpir el ataque conforme a COMBAT-005 y a las restricciones contextuales aplicables.

La cancelación del ataque activo y el descarte del pendiente forman una única consecuencia de gestión de la secuencia de ataques. Tras ella, el sistema no conserva ninguno de los dos ataques anteriores.

### 3.1.2 Inmutabilidad de las demás acciones durante su ejecución

Una vez que una acción distinta de un ataque ha comenzado a ejecutarse, no puede cancelarse ni sustituirse por otro comando. Los comandos posteriores no interrumpen esa ejecución; deberán esperar a que la acción termine y el sistema vuelva a admitir una nueva acción.

Esta regla comprende las acciones defensivas, los desplazamientos discretos, las habilidades especiales y las interacciones no combativas, siempre que hayan comenzado su ejecución. Caminar permanece como comando continuo independiente, no como una acción discreta con una ejecución que deba cancelarse.

Las habilidades especiales conservan además su precedencia sobre los ataques y su condición expresa de no cancelables una vez iniciadas.

La excepción son los ataques: otra acción puede cancelar un ataque cuando las reglas de transición lo permitan. En ese caso se cancela el ataque activo y se vacía también el espacio del ataque pendiente, conforme a COMBAT-010-B.

### 3.2 Resto de acciones: último comando

Las acciones que no son ataques no se acumulan en una cola FIFO. El sistema conserva únicamente el comando más reciente, sujeto a las reglas de disponibilidad, compatibilidad y cancelación de la acción.

Esto comprende, entre otras, las acciones defensivas, las habilidades especiales y las acciones no combativas. Las interacciones no combativas se detallan en la sección 7.

Caminar constituye una excepción: no sustituye ni se acumula como una acción discreta en el selector de comandos. Es un comando continuo e independiente.

### 3.3 Caminar

- Caminar responde a comandos direccionales.
- El desplazamiento continúa mientras el comando direccional correspondiente permanezca activo.
- Se detiene cuando el comando deja de estar activo.
- Comandos simultáneos en sentidos opuestos sobre el mismo eje se neutralizan entre sí: el resultado sobre ese eje es desplazamiento neto cero.
- Caminar no ocupa la cola de ataques ni el espacio de último comando de las demás acciones.

## 4. Movimiento y comandos acoplables

### 4.1 Sprint

El sprint es un comando adicional que se acopla al movimiento. No constituye por sí mismo una dirección de desplazamiento.

### 4.2 Salto

El salto también es un comando adicional acoplable al movimiento. Su disponibilidad y comportamiento dependen del estado espacial y de las restricciones particulares del movimiento en curso.

La condición temporal aprobada para atacar mientras se camina, corre o salta es que el movimiento correspondiente ya haya comenzado su animación antes de iniciar el ataque. Esta condición no convierte la animación en autoridad lógica: el núcleo debe representar el inicio del movimiento mediante su estado temporal y el cliente presenta la animación correspondiente.

### 4.3 Desplazamientos especiales

Se conservan las restricciones específicas aprobadas:

- **Gancho:** el desplazamiento con gancho pertenece al conjunto de desplazamientos durante los cuales se permite atacar, sujeto a la condición temporal general de que el movimiento ya haya comenzado.
- **Escalada:** permite saltar, desplazarse en las dos direcciones disponibles en ambos sentidos y utilizar el gancho si existe una superficie válida dentro de su radio de uso.
- **Sprint lateral por pared:** durante este movimiento solo se permite bloquear o saltar impulsándose en diagonal hacia delante y utilizando la pared como superficie de impulso.
- **Sprint vertical por pared:** contempla el salto hacia atrás. Puede mantenerse la escalada mediante saltos entre dos paredes opuestas cuando la separación permita alcanzarlas.
- **Balanceo en sogas o barras horizontales:** solo permite saltar hacia delante o hacia atrás mientras se está en ese movimiento.
- **En el aire:** se permite bloquear o atacar, sin eliminar las restricciones más específicas de un movimiento concreto, como las del balanceo.

Las distancias, radios, velocidades, duraciones y umbrales no especificados aquí deben proceder de los datos de contenido o de decisiones posteriores; no se fijan valores implícitos.

## 5. Ataques y concurrencia con movimiento

Los ataques fuertes y débiles son los únicos comandos que utilizan el espacio de ataque pendiente. El ataque que comienza a ejecutarse abandona ese espacio; mientras continúa activo, el siguiente ataque puede ocuparlo. Las nuevas entradas posteriores reemplazan el ataque pendiente por la más reciente, sin alterar el ataque en ejecución.

El jugador puede atacar mientras camina, corre o salta, y también durante el desplazamiento con gancho. Para que el ataque se ejecute, el comando de ataque debe recibirse durante la ejecución del movimiento correspondiente, después de que este haya comenzado.

Si el comando de ataque se introduce antes de que comience uno de esos desplazamientos, el ataque pendiente se descarta cuando el desplazamiento se ejecuta. No se conserva para ejecutarlo automáticamente durante el movimiento. Para atacar, el jugador debe introducir un nuevo comando de ataque mientras el desplazamiento ya está en curso.

Por tanto, no existe una excepción a la regla de descarte del ataque pendiente para correr, saltar o usar el gancho: la compatibilidad consiste en permitir una nueva orden de ataque durante la acción de movimiento, no en conservar una orden anterior. Caminar mantiene su tratamiento independiente y continuo.

## 6. Habilidades especiales y precedencia

- Las habilidades especiales tienen mayor precedencia que los ataques.
- Una habilidad especial, una vez iniciada, no puede cancelarse.
- La regla de no cancelación es una propiedad de la ejecución ya iniciada; no debe confundirse con la selección o conservación de comandos todavía no ejecutados.
- La precedencia significa que, ante una competencia de ejecución con un ataque, la habilidad especial tiene prioridad.

No se define aquí una prioridad total entre habilidades especiales y todas las demás acciones, ni una política de sustitución entre dos habilidades especiales. La prioridad de la habilidad especial frente a los ataques y el descarte del ataque pendiente al comenzar su ejecución sí están definidos en la sección 6.1.

### 6.1 Descarte del ataque pendiente al iniciar una habilidad especial

Cuando una habilidad especial comienza a ejecutarse, el ataque pendiente se descarta y la cola de ataques queda vacía.

- La habilidad especial tiene precedencia sobre los ataques.
- El ataque pendiente no se conserva para ejecutarse después de la habilidad.
- La habilidad especial no puede cancelarse una vez iniciada.
- Esta regla se aplica al inicio de la ejecución de la habilidad especial; no implica que un comando recibido antes de ese momento cancele por sí solo otra acción activa.

## 7. Acciones e interacciones no combativas

Las interacciones no combativas se gestionan igual que las demás acciones no combativas:

- No se almacenan en la cola de ataques.
- No se acumulan en una cola FIFO propia.
- Se conserva únicamente el comando más reciente.
- Su ejecución queda sujeta a que la interacción esté disponible y a las condiciones del contexto.
- La recepción de una interacción nueva no autoriza por sí sola a cancelar una acción activa: cualquier reemplazo debe respetar las reglas de cancelación y compromiso que correspondan.

Esta política se aplica a las interacciones como categoría de entrada. No define aquí las condiciones particulares de cada objeto, personaje, mecanismo o punto interactivo.

## 8. Acciones defensivas y descarte del ataque pendiente

Cuando se ejecuta una acción defensiva, el ataque pendiente se descarta. La categoría defensiva comprende las acciones defensivas que el sistema permita en el contexto actual; su elegibilidad concreta sigue regida por las decisiones de combate correspondientes.

La regla de descarte no altera las reglas de COMBAT-002, COMBAT-003, COMBAT-004 y COMBAT-005 sobre bloqueo, bloqueo perfecto, esquiva, salto defensivo, contraataques contextuales, ventanas y compromiso.

### 8.1 Prioridad de defensa frente a ataque pendiente (COMBAT-010-F)

Cuando un ataque está ejecutándose y ya ha terminado su ventana válida de cancelación, una nueva acción defensiva no interrumpe ese ataque. La defensa queda seleccionada para ejecutarse inmediatamente después de que termine el ataque activo. El ataque que permanecía pendiente se descarta y no se ejecuta antes de la defensa.

La recepción de la defensa no prolonga ni reabre la ventana de cancelación del ataque. Tampoco crea una excepción a las reglas de compromiso y cancelación de COMBAT-005. Si la defensa se recibe mientras todavía existe una ventana válida que autoriza cancelar el ataque, se aplican las reglas ya aprobadas para esa transición, incluida la eliminación del ataque pendiente conforme a COMBAT-010-B.

## 9. Prioridad de las reglas y relación con el scheduler

Esta especificación gobierna la **política de entrada del jugador**. No reemplaza:

- COMBAT-002: elegibilidad y resolución del bloqueo perfecto.
- COMBAT-003: esquiva física sin invulnerabilidad y sus restricciones.
- COMBAT-004: respuestas permitidas por ataque y contraataques contextuales.
- COMBAT-005: cancelación, compromiso, fases y concurrencia.
- COMBAT-009: interpretación compartida de comandos defensivos.

El documento `combat-encounter-action-scheduler-v1.md` describe actualmente una cola FIFO genérica cuando una acción no puede coexistir ni cancelar otra. Esa conducta no debe aplicarse como política de almacenamiento de comandos libres del jugador sin pasar antes por esta política: las acciones no combativas no deben convertirse en una cola FIFO y los ataques solo disponen de un espacio pendiente. El scheduler puede conservar mecanismos internos de planificación si son necesarios para ejecuciones ya aceptadas, NPC u otros procesos, pero no debe exponerlos como acumulación ilimitada de comandos del jugador.

## 10. Requisitos de integración y pruebas

La integración debe poder demostrar, como mínimo:

1. Nunca existen más de un ataque pendiente.
2. Ninguna acción distinta de ataque entra en la cola de ataques.
3. Una nueva acción no combativa sustituye el comando no ejecutado anterior de esa política.
4. Caminar permanece como entrada continua independiente.
5. Direcciones opuestas simultáneas sobre un mismo eje producen desplazamiento neto cero en ese eje.
6. Sprint y salto pueden acoplarse al movimiento sin convertirse en una cola de acciones discretas.
7. La ejecución de una acción defensiva descarta el ataque pendiente.
8. La ejecución de un desplazamiento distinto de caminar descarta el ataque pendiente; un nuevo comando de ataque recibido después de que caminar/correr/saltar/gancho ya haya comenzado puede ejecutarse durante ese movimiento.
9. Una habilidad especial tiene precedencia sobre un ataque y no puede cancelarse una vez iniciada.
10. Las interacciones no combativas usan el mismo selector de último comando que las demás acciones no combativas.
11. Las restricciones de escalada, pared, gancho, balanceo y estado aéreo se validan según el movimiento contextual.
12. La recepción de un comando no cancela por sí sola una acción activa; el reemplazo se valida mediante las ventanas y excepciones aplicables.

### Aspectos fuera del alcance de esta política

- La interacción entre una habilidad especial y un ataque pendiente está resuelta: al comenzar la habilidad especial se descarta el ataque pendiente y se vacía la cola, conforme a COMBAT-010-E.
- El comportamiento observable de “último comando” está resuelto: se conserva un único comando no combativo más reciente. La implementación puede organizar internamente sus canales de otra forma solo si mantiene exactamente ese resultado.
- Las condiciones espaciales y los parámetros concretos aún no definidos para escalada, pared, gancho, balanceo y otros desplazamientos pertenecen al diseño del sistema de movimiento. No reabren ni modifican la política de entrada aquí aprobada.
