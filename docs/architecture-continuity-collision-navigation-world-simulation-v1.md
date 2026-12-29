# Punto de continuidad arquitectónica: colisiones, navegación y simulación del mundo

**Fecha:** 29 de diciembre de 2026  
**Proyecto:** Mythical Exodus  
**Estado:** principios de diseño propuestos para guiar la siguiente etapa; no constituyen todavía contratos técnicos implementados ni autorización para reescribir el runtime.  
**Rama documental:** `architecture/mythical-exodus-first-audit-v1`  
**Alcance:** núcleo lógico independiente del motor gráfico. Este documento complementa la auditoría técnica inicial y pasa a ser el punto de continuidad para el diseño de colisiones, locomoción, navegación y ciclo de simulación.

---

## 1. Decisión de continuidad

La siguiente etapa debe ampliar el runtime lógico existente mediante sistemas especializados que convivan con el combate actual. No se rediseñará el runtime completo para integrar colisiones, navegación y simulación del mundo.

Se preservan las reglas de combate, el scheduler, la política COMBAT-010, los contratos de checkpoint y SAVE-01 que ya están implementados en la rama de trabajo. Cualquier cambio en esas áreas deberá justificarse por una necesidad comprobada, mantener compatibilidad cuando corresponda y demostrar que no altera reglas aprobadas.

El orden de trabajo será incremental: aislar una pieza fundamental, definir su contrato, validarla en un entorno headless y solo entonces integrarla con el siguiente sistema.

## 2. Principios rectores

### 2.1. Colisiones: detección y respuesta son responsabilidades distintas

La detección responde exclusivamente a preguntas geométricas:

- ¿Qué cuerpos o formas pueden entrar en contacto?
- ¿En qué instante del desplazamiento ocurre el primer contacto?
- ¿Cuál es la normal de contacto fiable?
- ¿Qué información geométrica adicional conviene conservar para diagnóstico?

La respuesta responde a una pregunta de política de movimiento:

- ¿Qué parte del desplazamiento solicitado puede conservarse?
- ¿Qué componente debe eliminarse?
- ¿Cómo continúa el movimiento después del contacto?

La detección no decide si el personaje se desliza, rebota, se detiene, recibe daño o activa una regla de juego. La respuesta no vuelve a calcular la geometría del contacto. Ambas etapas se ejecutan en secuencia mediante contratos explícitos.

### 2.2. Movimiento por barrido y primer instante de contacto

Para cuerpos en movimiento, la pregunta principal no será únicamente si la posición final está dentro de un obstáculo. Debe comprobarse si el trayecto recorrido cruza una geometría antes de alcanzar esa posición.

El resultado mínimo de una consulta de barrido debe identificar:

- el primer tiempo de contacto dentro del intervalo consultado;
- la normal de contacto;
- la identidad o referencia estable del obstáculo;
- el punto de contacto, cuando el algoritmo pueda producirlo de forma fiable y resulte útil para diagnóstico.

La normal es el dato que gobierna la respuesta. Un punto de contacto aproximado no compensa una normal incorrecta. Un algoritmo que solo detecta penetración al final del desplazamiento no satisface por sí mismo este contrato de barrido.

La representación temporal y las tolerancias deberán ser deterministas y coherentes con el paso lógico fijo. No se introducirán dependencias del reloj de pared.

### 2.3. Unificar formas mediante el espacio de configuración

La dirección conceptual preferida es reducir consultas entre pares de formas a consultas punto-contra-forma-expandida mediante la suma de Minkowski, cuando la representación geométrica y el algoritmo elegido lo permitan.

Esto puede reducir la proliferación de resolutores específicos para cada pareja de formas. No implica que toda forma se convierta automáticamente en una caja ni que todos los casos tengan la misma dificultad numérica. Las formas soportadas, sus expansiones y los límites de cada algoritmo deben quedar explícitos.

La primera validación no intentará resolver todas las parejas geométricas del juego. Se comenzará por una forma de cuerpo y una forma de obstáculo representativas, con un contrato pequeño y pruebas independientes.

### 2.4. Deslizamiento como proyección iterativa

El deslizamiento no debe introducirse como una colección de reglas especiales para paredes, esquinas y pasillos.

La política general propuesta es:

1. obtener el primer contacto del desplazamiento solicitado;
2. avanzar hasta el contacto;
3. calcular el desplazamiento restante;
4. proyectar el desplazamiento restante sobre el plano definido por la normal;
5. repetir la consulta con el nuevo desplazamiento;
6. detenerse cuando no quede desplazamiento útil, se alcance el límite determinista de iteraciones o una regla explícita de movimiento lo ordene.

Esta política es una hipótesis de respuesta general, no una decisión final sobre todos los materiales, superficies o modos de locomoción. Rebote, adherencia, escalada, gancho y otras respuestas especiales deben seguir siendo políticas explícitas.

### 2.5. Las esquinas son el criterio de robustez

Una implementación no se considerará validada por funcionar únicamente contra una cara plana.

Las pruebas deben incluir, como mínimo:

- contacto frontal contra una cara;
- contacto tangencial y movimiento paralelo;
- esquina formada por dos caras;
- arista y vértice;
- cuña o corredor estrecho;
- contacto inicial ya solapado;
- desplazamiento que alcanza más de una superficie durante el mismo tick;
- cuerpos que se mueven a velocidades distintas, si el contrato de la consulta lo contempla.

Los casos de esquina y de contacto múltiple son criterios de aceptación, no mejoras opcionales.

## 3. Navegación transversal: tres escalas separadas

La navegación se organizará como una pila de decisiones con representaciones y algoritmos distintos.

### 3.1. Escala global: elección de ruta

La ruta global decide a qué regiones, superficies o puntos de tránsito debe dirigirse una entidad.

Para la movilidad prevista en Mythical Exodus, el modelo objetivo no será exclusivamente un NavMesh convencional. Se propone un **grafo de movimiento** cuyos nodos representen elementos transitables tipados, por ejemplo:

- suelo;
- pared habilitada para desplazamiento;
- borde o punto de agarre;
- anclaje de gancho;
- cuerda, barra u otro soporte de balanceo;
- puntos de transición entre superficies.

Las aristas representan transiciones autorizadas entre nodos e incluyen costes explícitos. Los costes podrán expresar tiempo, riesgo u otras magnitudes aprobadas por diseño; no se fijarán fórmulas ni ponderaciones sin decisiones de juego.

A* es un candidato natural para consultar rutas sobre este grafo. La elección del algoritmo no sustituye la definición de nodos, aristas, costes y restricciones.

### 3.2. Autoría del grafo

La propuesta es que el grafo sea contenido de diseño, validado y preparado fuera del ciclo de simulación, en vez de reconstruirse indiscriminadamente a partir de toda la geometría durante el runtime.

Esto da control sobre qué superficies son transitables y qué transiciones forman parte del lenguaje de movimiento del juego. También permite detectar contenido inválido antes de ejecutar la simulación.

La geometría física y el grafo de navegación tienen propósitos distintos: una superficie puede existir físicamente sin ser una ruta autorizada, y una transición de navegación debe tener una referencia geométrica válida. La herramienta de autoría deberá comprobar esa correspondencia.

### 3.3. Escala local: movimiento del tick

La navegación local determina cómo ejecutar el siguiente desplazamiento dentro del estado y de las restricciones actuales. Debe consultar la detección/respuesta de colisiones y respetar el modo de locomoción activo.

No debe recalcular la ruta global en cada operación geométrica ni decidir por sí sola las transiciones de estado.

### 3.4. Escala de estado: modo de locomoción

Una máquina de estados de locomoción define cómo se mueve la entidad en cada modo. Entre los modos previstos están:

- suelo;
- aire;
- pared;
- escalada;
- gancho;
- balanceo.

Cada modo podrá definir sus parámetros de movimiento, control, gravedad, restricciones y compatibilidades. Los valores concretos y las fórmulas siguen pendientes de diseño y no se deben inventar para completar la arquitectura.

El pathfinding propone el destino o la ruta; la máquina de estados determina cómo se ejecuta el movimiento para alcanzarlo.

### 3.5. Las transiciones son reglas explícitas de gameplay

Entrar y salir de un modo debe depender de condiciones explícitas, deterministas y comprobables.

Ejemplos de transiciones que necesitarán contratos propios:

- iniciar y terminar una carrera por pared;
- adquirir y soltar un anclaje de gancho;
- comenzar y finalizar un balanceo;
- pasar de aire a suelo al aterrizar;
- entrar o salir de escalada;
- perder una superficie válida y resolver la consecuencia.

No se confiará en que estas transiciones aparezcan accidentalmente como resultado de la física. Cada transición debe declarar sus precondiciones, evento o comando que la solicita, resultado y prioridad frente a otras transiciones.

### 3.6. Evitación entre agentes

La evitación local entre agentes no forma parte del pathfinding global.

- El pathfinding decide la ruta.
- La evitación decide una velocidad local que reduce conflictos con otros agentes.
- La locomoción ejecuta esa velocidad bajo las restricciones del modo activo y las colisiones.

Son capas separadas. La evitación no debe modificar silenciosamente la ruta ni convertirse en autoridad sobre las reglas de locomoción.

## 4. Simulación del mundo: una tubería ordenada por tick

La simulación debe tener un orden de fases explícito y estable. El orden es parte del contrato del runtime: determina qué datos están disponibles, qué cambios se observan en cada fase y cómo se resuelven escrituras competidoras.

La secuencia exacta aún debe diseñarse contra los sistemas reales del repositorio. Como principio, cada tick deberá distinguir claramente:

1. **Recepción y normalización de comandos:** input del jugador, IA y sistemas externos producen comandos; no mutan directamente el estado autoritativo.
2. **Admisión y validación:** las políticas correspondientes seleccionan, aceptan o rechazan comandos sin confundir la entrada del jugador con la planificación interna.
3. **Aplicación de comandos:** los comandos aceptados se aplican en un límite de tick definido.
4. **Planificación y avance de acciones:** el scheduler ejecuta las acciones temporales aceptadas conforme a sus contratos.
5. **Movimiento y colisiones:** se calcula el desplazamiento, se detectan contactos y se aplica la política de respuesta.
6. **Resolución de consecuencias:** se procesan los efectos de juego derivados del tick, con propietarios y orden explícitos.
7. **Publicación:** se emiten eventos y se produce el snapshot inmutable correspondiente al estado final del tick.

Esta lista es una estructura de diseño para concretar, no una afirmación de que el runtime actual ya ejecute todas estas fases ni de que el orden interno actual deba sustituirse de una vez. Antes de fijar el contrato definitivo habrá que mapear las fases existentes de scheduler, movimiento, impactos, outbox y checkpoints, y conservar las precedencias ya validadas.

### 4.1. Comandos en lugar de mutaciones externas

Los adaptadores de input y los productores de IA deben expresar intenciones mediante comandos. No deben escribir directamente posición, vitalidad, postura, estado de acciones ni otras proyecciones autoritativas.

El límite exacto de aplicación debe ser el inicio de un tick lógico definido. La recepción de un comando no debe alterar a mitad de tick los resultados que ya se están calculando.

Esto favorece replay, determinismo y desacoplamiento, pero exige definir identificadores, orden estable, validación, rechazo, expiración y tratamiento de comandos repetidos. No se afirmará que guardar comandos por sí solo garantiza replay determinista.

### 4.2. Un único estado lógico autoritativo

El estado lógico del juego es la autoridad. Un renderer o adaptador gráfico lo consulta; no decide ni corrige posiciones o reglas.

Si una presentación necesita un dato que no está disponible, se debe evaluar si corresponde añadirlo al snapshot público o emitir un evento. No se expondrán objetos mutables internos para resolver una carencia de presentación.

### 4.3. Frontera de presentación: snapshot inmutable y eventos

El consumidor gráfico debe recibir dos tipos de información:

- **Snapshot:** descripción inmutable del estado relevante del mundo en un tick concreto.
- **Eventos:** hechos ocurridos durante ese tick, por ejemplo contacto, aterrizaje, muerte o cambio de estado.

El renderer no debe consultar el estado interno del scheduler, los calculadores ni los almacenes de dominio. El contrato de snapshot deberá ser suficiente para representar la presentación autorizada.

### 4.4. Interpolación fuera de la lógica

La simulación avanza en ticks fijos. La interpolación entre snapshots corresponde al adaptador de presentación, utilizando el factor temporal que este recibe.

La interpolación visual no puede retroalimentar la posición lógica ni modificar la detección de colisiones. La lógica conserva su estado discreto y determinista; el renderer suaviza la representación entre estados publicados.

### 4.5. Determinismo como disciplina de implementación

El uso de paso fijo y aritmética decimal no basta. Los sistemas nuevos deberán respetar, como mínimo:

- orden estable de iteración y resolución;
- semilla explícita para cualquier aleatoriedad;
- ausencia de dependencia del reloj de pared;
- representación numérica definida para el estado autoritativo;
- límites deterministas de iteración y criterios de convergencia;
- reglas explícitas para escrituras concurrentes;
- orden estable de comandos y eventos;
- pruebas que repitan entradas y comparen resultados.

La paralelización no se introducirá si no existe un contrato que garantice el mismo resultado lógico.

## 5. Renderer nulo como prueba de frontera

Se propone un consumidor de snapshots y eventos que no dibuje nada y no tenga capacidad de modificar el runtime.

Su función es comprobar que:

- el runtime puede avanzar sin motor gráfico;
- los snapshots contienen la información pública necesaria;
- los eventos describen los hechos relevantes;
- ninguna regla de movimiento o colisión depende de una animación o de una consulta al renderer;
- los consumidores pueden operar únicamente con los contratos publicados.

El host headless existente y este consumidor nulo no deben confundirse automáticamente: primero hay que comprobar qué responsabilidades ya cumple `HeadlessCombatRuntime` y qué contrato adicional sería necesario. No se duplicará el host ni se creará otra composición raíz sin una necesidad demostrada.

## 6. Orden de validación e implementación

No se construirá todo el sistema de colisiones o navegación antes de probar sus piezas fundamentales.

### Incremento 0 — Inventario de lo existente

Antes de escribir código:

- localizar las geometrías y consultas de barrido que ya existen para arma-cuerpo y arma-arma;
- distinguir detección de contacto de resolución de movimiento;
- identificar las representaciones actuales de posición, orientación, velocidad y cuerpos;
- mapear el orden real del tick en `HeadlessCombatRuntime`;
- identificar los contratos de snapshot, eventos, checkpoint y outbox;
- registrar qué partes son específicas del combate y cuáles podrían servir a locomoción.

**Aceptación:** mapa de reutilización y brechas sin duplicar geometría ya existente ni atribuirle capacidades que no tiene.

### Incremento 1 — Primer barrido de locomoción

Diseñar una consulta de barrido mínima para una forma de cuerpo representativa contra un obstáculo sencillo.

Validar de forma aislada:

- primer instante de contacto;
- normal;
- ausencia de tunneling en los escenarios cubiertos;
- contacto inicial y límites numéricos.

**Aceptación:** pruebas headless deterministas, sin respuesta de movimiento mezclada en el detector.

### Incremento 2 — Respuesta de movimiento

Conectar la consulta con una política independiente de desplazamiento restante y proyección.

Añadir las pruebas de cara, esquina, arista, vértice, cuña y contactos sucesivos.

**Aceptación:** el detector no contiene reglas de gameplay y la respuesta no recalcula geometría.

### Incremento 3 — Máquina de estados de locomoción

Definir primero los estados y las transiciones mínimas necesarias para el movimiento del jugador. Integrar caminar y movimiento continuo existente sin cambiar COMBAT-010 ni la semántica de las acciones comprometidas.

Incorporar los modos de carrera, salto, aire, pared, escalada, gancho y balanceo de forma incremental, según sus contratos y decisiones de diseño.

**Aceptación:** matriz de transiciones y compatibilidades con pruebas deterministas; las reglas no dependen de animaciones.

### Incremento 4 — Grafo de movimiento y navegación

Definir el formato authored del grafo, validación offline, nodos, aristas, costes y consulta de rutas. Integrar una ruta con la máquina de estados sin convertir el grafo en autoridad sobre la física local.

**Aceptación:** rutas válidas sobre contenido controlado y transiciones rechazadas de forma explícita cuando no cumplen sus condiciones.

### Incremento 5 — Pipeline de simulación y presentación

Reconciliar el orden actual del tick con comandos, movimiento, colisiones, consecuencias, eventos y snapshots. Añadir el consumidor nulo si las pruebas demuestran que cubre una frontera todavía no cubierta.

**Aceptación:** misma secuencia de comandos produce el mismo estado y eventos; la presentación no puede mutar el estado lógico.

### Incremento 6 — Evitación y ampliación de mundo

Solo después de validar ruta, locomoción y colisiones por separado, evaluar evitación entre agentes y su interacción con el movimiento local. Ampliar después a otros agentes y sistemas del mundo.

**Aceptación:** la evitación no altera la ruta global ni infringe las restricciones del modo de locomoción.

## 7. Límites y decisiones todavía no aprobadas

Este documento no fija todavía:

- dimensiones, radios, alturas ni perfiles definitivos de colisión de personajes;
- catálogo completo de primitivas geométricas;
- algoritmo numérico final para todas las parejas de formas;
- tolerancias, epsilon o límite final de iteraciones;
- materiales, fricción, rebote, adherencia o respuesta especial por superficie;
- fórmulas de velocidad, aceleración, gravedad o control aéreo;
- reglas espaciales concretas para gancho, escalada, wall-run y balanceo;
- estructura final del grafo, costes y heurística de A*;
- política de evitación entre agentes;
- orden definitivo y exhaustivo de todas las fases del tick;
- formato final de snapshots y eventos;
- persistencia del mundo y de entidades espaciales.

Estos asuntos requieren decisiones de diseño y contratos verificables. No se resolverán mediante supuestos de implementación.

## 8. Compatibilidad con las decisiones y sistemas existentes

Los desarrollos de esta iniciativa deberán respetar:

- el motor lógico como autoridad independiente de Unity, Unreal o cualquier otro renderer;
- el reloj lógico y el avance por ticks;
- la separación entre política de entrada del jugador, admisión y scheduler;
- COMBAT-010 y las reglas de acciones comprometidas;
- el movimiento root motion ya existente y su precedencia documentada frente a la locomoción continua, hasta que se apruebe otra política;
- la decisión de que el input continuo es transitorio y no forma parte del guardado duradero del jugador;
- SAVE-01: el guardado del jugador no se convierte en guardado de encuentros interrumpidos ni en persistencia integral del mundo;
- las reglas aprobadas de combate y sus fórmulas.

Una nueva consulta de colisión para locomoción no debe confundirse con los barridos geométricos ya usados para detectar contactos de armas. Podrán compartir fundamentos o primitivas si la auditoría demuestra compatibilidad, pero sus contratos y resultados de gameplay son diferentes.

## 9. Criterio de continuidad

El primer trabajo después de este documento es el **Incremento 0: inventario de geometría, movimiento y orden real del tick**. No se comenzará implementando un NavMesh, un grafo completo, una máquina de estados global o un nuevo runtime.

La primera pieza técnica que deberá validarse será el barrido de una forma de cuerpo contra un obstáculo sencillo, con detección y respuesta separadas y pruebas explícitas de esquinas. Una vez estable, esa base permitirá avanzar hacia locomoción contextual y navegación sin rediseñar el combate.

La extracción a Framework Multijuegos continúa aplazada hasta que Mythical Exodus tenga estas capacidades integradas y validadas en su propio runtime.

---

## Registro de cambios

- **2026-12-29:** se establece este punto de continuidad a partir de los principios de diseño acordados para colisiones, navegación transversal y simulación del mundo. Se registra como dirección arquitectónica pendiente de especificación e implementación, sin modificar las reglas de combate ni declarar terminados los sistemas descritos.
