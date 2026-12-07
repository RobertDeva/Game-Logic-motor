# Mythical Exodus — registro de decisiones del sistema de combate

**Estado:** registro vivo de decisiones funcionales aprobadas  
**Última actualización:** 2026-12-07  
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

**Estado:** Aprobada y ya reflejada en el código/documentación vigente  
**Fecha de confirmación en esta revisión:** 2026-12-07

### Regla

La recuperación bajo presión es el 10 % de la tasa de recuperación normal derivada de los atributos. Por tanto, progresa junto con la recuperación normal y no es una tasa fija independiente.

| Estado | Tasa base |
|---|---:|
| Sin presión | 5–8 % de Postura máxima por segundo |
| Bajo presión | 0,5–0,8 % de Postura máxima por segundo |

La tasa normal progresa desde el 5 % hasta el 8 % mediante los atributos correspondientes. Bajo presión se conserva el 10 % de esa tasa normal.

La penalización por Vitalidad se aplica a ambas tasas:

- No hay penalización con Vitalidad total igual o superior al 80 %.
- Por debajo del 80 %, cada descenso de cinco puntos porcentuales reduce otro 10 % de la velocidad de recuperación restante.
- La reducción es compuesta y se interpola continuamente, no se aplica mediante escalones discretos.
- Se aplica al jugador y a los enemigos.
- La proporción se calcula con la Vitalidad total restante respecto a la Vitalidad máxima total, incluyendo todas las barras cuando existan.

### Resolución de la divergencia de auditoría

La auditoría anterior describía como divergencia que la recuperación bajo presión fuese el 10 % de la recuperación normal. Esa observación queda **resuelta y deja de ser una divergencia**: el usuario confirmó que prefiere el modelo actual porque acompaña la progresión del personaje.

La regla ya está documentada en `docs/integrated-defense-posture-system.md` y el commit `491b7f928d0a66445fe5be9273f3ef87137cd550` actualizó `PostureRecoveryCalculator` y sus pruebas para aplicar tasas continuas del 5–8 % y el factor del 10 % bajo presión.

No se requiere revertir ese comportamiento.

---

## Decisión COMBAT-002 — Bloqueo perfecto como redirección de fuerza

**Estado:** Aprobada en su definición funcional; integración/contratos por verificar  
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

El bloqueo perfecto solo es válido contra estos tres tipos de ataque:

1. Golpe físico convencional.
2. Ataque pesado.
3. Estocada.

No es válido contra:

- Barridos.
- Agarres.
- Ataques de área.

La lista de compatibilidades debe formar parte de los datos/definición del ataque. La técnica no debe neutralizar automáticamente ataques que exijan otra respuesta.

### Requisitos del defensor

La capacidad técnica del defensor no modifica esta mecánica ni la distribución de fuerza. No se debe escalar el 90/10 mediante Fuerza, Destreza, nivel o una estadística técnica.

La compatibilidad del ataque y la ejecución temporal correcta determinan si la respuesta puede producirse. No se añade una comprobación de capacidad técnica del defensor.

### Consecuencia arquitectónica

Debe existir una única interpretación funcional del bloqueo perfecto. `ImpactResonanceCalculator` puede conservar la responsabilidad matemática de la resonancia y la distribución; el resolvedor de acciones/defensa debe decidir si el ataque admite esta respuesta y coordinar su aplicación. No deben coexistir dos resolvedores con reglas incompatibles.

La definición genérica previa de “desvío perfecto” en el modelo matemático debe revisarse contra esta decisión para evitar que parezca una mecánica universal o separada sin aprobación.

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

Estas reglas son referencias funcionales. Cada ataque concreto debe declarar su trayectoria, alcance y geometría; la resolución debe evaluar el desplazamiento real contra esa geometría.

La respuesta espacial concreta para otras familias (por ejemplo, barridos, estocadas y ataques de área) debe conservarse en la matriz de respuestas contextuales del ataque y verificarse con las decisiones históricas correspondientes antes de declararse cerrada en este registro.

### Compromiso y acciones durante la esquiva

La esquiva es una excepción al sistema general de cancelación del jugador:

- La esquiva no puede cancelarse para sustituirla por otra acción.
- Durante su animación se pueden ejecutar acciones compatibles, incluidas acciones ofensivas.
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

## Registro de divergencias resueltas y pendientes

| Tema | Estado tras esta revisión |
|---|---|
| Recuperación bajo presión calculada como 10 % de la normal | Resuelto: comportamiento aprobado, no divergencia |
| Bloqueo perfecto duplicado en dos resolutores | Regla funcional unificada; revisar y consolidar responsabilidades en código |
| Bloqueo perfecto aplicable a cualquier ataque | Resuelto: solo golpe convencional, ataque pesado y estocada |
| Capacidad técnica del defensor altera la redirección | Resuelto: no influye |
| Esquiva con invulnerabilidad | No corresponde al diseño; las colisiones permanecen activas |
| Dirección de esquiva según trayectoria | Definida para tajos verticales, horizontales y diagonales |
| Resolución física de hitboxes y trayectorias | Implementación pendiente según auditoría |
| Respuestas espaciales para todas las familias de ataques | Pendiente de cotejo/definición por familia |
| Acciones concurrentes durante esquiva | Regla definida; implementación pendiente |
| Cancelación de acciones del jugador y compromiso enemigo | Regla definida; integración pendiente |

## Protocolo de actualización

Cada nueva decisión se añadirá como una entrada numerada `COMBAT-NNN`, con:

- Estado y fecha.
- Regla aprobada en lenguaje funcional.
- Condiciones y excepciones.
- Consecuencias arquitectónicas.
- Referencia al código/documentación que la implementa, si existe.
- Divergencias resueltas y tareas pendientes.

Una propuesta del asistente nunca se convertirá en decisión aprobada sin confirmación expresa del usuario.
