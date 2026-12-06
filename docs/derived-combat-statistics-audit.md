# Auditoría de atributos y estadísticas derivadas de combate — Mythical Exodus

**Fecha de auditoría:** 2026-12-06  
**Rama inspeccionada:** `main`  
**Commit inspeccionado:** `e3bb2813fe846b024c12eadf564434649ca240e0`  
**Alcance:** contraste entre atributos primarios, especificación matemática y código existente.  
**Estado:** auditoría de brechas; no modifica ni aprueba nuevas reglas de diseño.

## 1. Dictamen ejecutivo

Los ocho atributos primarios están correctamente representados como valores independientes de 1 a 99. También existe una primera infraestructura de curvas de escalado y calculadoras ofensiva y defensiva.

Sin embargo, el repositorio todavía no implementa un sistema completo de estadísticas derivadas. Las curvas normalizan la contribución de cada atributo, pero no determinan por sí mismas qué estadísticas derivadas produce cada atributo. No existe aún una política central que calcule, por ejemplo, Vitalidad máxima, Postura máxima, Estabilidad postural, Resistencia a la ruptura, Recuperación de Postura, capacidad de carga, crítico y evasión a partir de los ocho atributos.

La brecha principal no es la ausencia de atributos: es la ausencia de una matriz normativa y de un calculador de estadísticas derivadas que la aplique de forma coherente.

## 2. Estado comprobado de los ocho atributos

| Atributo | Regla documentada | Uso encontrado en código | Dictamen |
|---|---|---|---|
| Vitalidad | Determina la capacidad máxima de Vitalidad | La curva existe; no se encontró un calculador de Vitalidad máxima que la consuma | Parcial |
| Fuerza | Escalado de armas y acciones físicas que lo declaren | Permitida como coeficiente de daño directo | Parcial |
| Agilidad | Movimiento, escalada y capacidades físicas; no debe convertirse implícitamente en daño | No participa en las calculadoras ofensiva ni defensiva examinadas | Pendiente de su subsistema |
| Resistencia | Mitigación/resistencia por tipo y capacidad de soportar presión, según perfiles | Alimenta la contribución de resistencia a daño de Vitalidad, con límite configurado por perfil | Parcial |
| Voluntad | Aumenta todo tipo de daño y reduce duración de estados negativos | Se aplica un multiplicador ofensivo máximo de +15 %; no se encontró la aplicación a duración de estados | Parcial |
| Ruptura | La descripción original la relaciona con crítico y evasión; el modelo de Resonancia la usa como capacidad ofensiva para transmitir impactos | La calculadora ofensiva no la acepta como escalado directo; Resonancia recibe Ruptura derivada como entrada. No se encontró cálculo de crítico ni evasión | Parcial y responsabilidad por cerrar |
| Destreza | Escalado del daño de Artes de Combate | Se permite como coeficiente genérico de cualquier componente directo | Parcial; el código es más amplio que la regla documentada |
| Armonía | Escalado del daño especial y acciones con afinidad energética | Se permite como coeficiente genérico de cualquier componente directo | Parcial; falta validar la clasificación del componente |

**Nota de autoridad (actualización 2026-12-05):** la matriz completa de la encuesta original ya fue recuperada del ZIP de conversaciones y quedó transcrita en [Matriz autoritativa de atributos y estadísticas derivadas](derived-statistics-authoritative-matrix.md). Esa matriz, y no la tabla provisional de este informe, es la autoridad para las relaciones Principal/Secundaria. Esta auditoría conserva su alcance de revisión técnica; no debe utilizarse para reconstruir ni modificar las selecciones del usuario.

## 3. Estadísticas derivadas ausentes o incompletas

El código inspeccionado no contiene una política central de derivación de estadísticas. Las siguientes magnitudes necesitan formar parte del contrato de estadísticas derivadas y conectarse a sus consumidores:

| Estadística derivada | Estado comprobado |
|---|---|
| Vitalidad máxima | Fórmula conceptual documentada; calculador no localizado |
| Daño físico / rating de ataque | Calculadora parcial con coeficientes declarados por arma/acción |
| Daño especial / energético | Calculadora parcial; depende de coeficientes de contenido |
| Bonificación universal de daño | Implementada desde Voluntad, hasta +15 % |
| Defensa plana | Se recibe desde perfiles de defensa; no se deriva de atributos en la calculadora |
| Resistencia porcentual por tipo | Resistencia contribuye mediante Endurance y un tope definido por perfil |
| Crítico: probabilidad y eficacia | Fórmula conceptual; calculador y límites efectivos no localizados |
| Evasión pasiva | Fórmula conceptual provisional; no implementada |
| Esquiva activa | No es equivalente a evasión pasiva; falta resolverla como acción temporal/movimiento |
| Postura máxima | Recurso configurable; no se encontró derivación desde atributos |
| Estabilidad postural | La Resonancia la recibe como perfil de entrada; no se encontró su derivación |
| Resistencia a la ruptura de Postura | Existe un parámetro genérico de resistencia a presión en el calculador antiguo; no está vinculada a un atributo ni diferenciada mediante una política normativa |
| Recuperación de Postura | Calculadora y curva configurables existentes; la tasa base se suministra desde fuera y no se deriva de atributos |
| Capacidad de carga | No se encontró implementación de su derivación |
| Peso/equipamiento y penalizaciones de movilidad | No se encontró una política integrada en el cálculo de estadísticas derivadas |

## 4. Hallazgos técnicos que deben corregirse o aclararse

### 4.1 Ruptura tiene responsabilidades documentales sin cerrar

El documento matemático todavía describe Ruptura como posible fuente de probabilidad crítica y evasión, mientras que el modelo de Resonancia la utiliza como estadística ofensiva del impacto. No es necesariamente incompatible, pero cada salida debe definirse en la matriz derivada y tener límites independientes. No debe introducirse un efecto implícito por el mero hecho de compartir atributo.

### 4.2 Resistencia a la ruptura y Estabilidad postural no tienen aún contratos separados

La Resonancia utiliza Estabilidad postural como capacidad estructural para absorber cada impacto. El calculador anterior de presión contiene un parámetro `postureResistance` que reduce la presión recibida. No existe una derivación normativa que indique qué atributo alimenta cada magnitud ni una especificación que evite que ambas terminen haciendo exactamente lo mismo.

La siguiente especificación debe preservar responsabilidades distintas:
- **Estabilidad postural:** respuesta estructural frente a cada impacto, según el modelo de Resonancia.
- **Resistencia a la ruptura:** debe tener una función distinta y explícita en el proceso de ruptura, no ser un segundo nombre para reducir toda presión recibida.
- **Postura máxima:** capacidad total del recurso; no equivale a estabilidad ni a resistencia.

No se fija aquí la fórmula de Resistencia a la ruptura: requiere respetar la matriz aprobada y una decisión de diseño explícita.

### 4.3 Existen dos modelos de presión que necesitan una autoridad única

`PosturePressureCalculator` implementa una composición multiplicativa genérica con `postureResistance`. El documento `posture-impact-resonance-model.md` declara que Resonancia sustituye las fórmulas genéricas anteriores de presión por bloqueo.

Debe documentarse con precisión qué canales conserva el calculador genérico (si alguno) y evitar que la presión de un mismo componente físico se procese por ambos modelos.

### 4.4 La regla de conversión Vitalidad → Postura tiene una contradicción documental

El modelo de Resonancia y la regla funcional confirmada describen la conversión proporcional 1:1 por porcentaje de Vitalidad máxima. Sin embargo, `combat-system-validation-report.md`, sección 4, contiene una frase que dice que la presión no equivale automáticamente a los puntos de Vitalidad perdidos ni se calcula como conversión 1:1.

La frase del informe contradice la regla funcional y el modelo de Resonancia actuales. Debe corregirse o delimitarse para que no se interprete como una reversión de la regla aprobada.

### 4.5 El resolver de desvío perfecto no expresa la asimetría aprobada por dirección

`PerfectDeflectResolver` aplica al defensor los multiplicadores de daño/ presión recibidos y reduce la Postura del atacante. Su contrato y sus pruebas son simétricos; no identifican si el defensor es jugador o enemigo.

La regla aprobada es asimétrica:
- Desvío perfecto del jugador: 10 % del impacto para el jugador y 90 % de presión asignada al atacante.
- Desvío perfecto del enemigo: 10 % para el enemigo defensor y el 90 % restante se descarta; nunca se aplica al jugador.

El modelo de Resonancia ya representa tipos de guardia diferenciados, pero no se encontró una orquestación que garantice que el resolver genérico no contradiga esa regla. Antes de integrar ambos componentes, debe existir una única política direccional y pruebas específicas para ambos casos.

### 4.6 La recuperación existe como calculadora, no como sistema temporal completo

`PostureRecoveryCalculator` calcula recuperación por tick según proporción de Vitalidad y si se recibió presión durante ese tick. El cálculo no incluye por sí solo el reloj, la programación de ticks ni la integración de Deuda de Impacto. Además, la tasa base se suministra externamente. La regla de recuperación del jugador no debe inferirse de la regla confirmada para enemigos.

### 4.7 Muertebendita tiene una regla adicional que debe contrastarse con el diseño

`MuertebenditaExecutionResolver` permite ejecutar cuando la Postura está rota o cuando la pista de Vitalidad ya está agotada. Para enemigos resistentes, una ejecución consume una barra y reinicia Postura; para enemigos normales, la ejecución los derrota.

Esto está cubierto por pruebas, pero debe confirmarse que la elegibilidad por Vitalidad agotada es una regla intencional y no una segunda ruta accidental de ejecución. La derrota por daño directo y la ejecución por ruptura deben permanecer diferenciadas.

## 5. Infraestructura que sí existe

La auditoría encontró los siguientes componentes implementados:

- `CharacterAttributes`: ocho atributos inmutables, cada uno limitado a 1–99.
- `AttributeScalingCurveSet`: curvas versionadas para los ocho atributos.
- `OffensiveDamageCalculator`: escalado declarado por componente y Voluntad hasta +15 %.
- `DefensiveDamageCalculator`: defensa plana, resistencia porcentual, vulnerabilidad e inmunidad por tipo.
- `CombatantResourceState` y `VitalityTrack`: Vitalidad segmentada y Postura separada.
- `PostureRecoveryCalculator` y `PostureRecoveryApplier`: cálculo y aplicación inmutable de recuperación.
- `ImpactResonanceCalculator`: modelo de presión por bloqueo y deuda estructural.
- `PerfectDeflectResolver`: primer resolver de consecuencias de desvío perfecto.
- `MuertebenditaExecutionResolver`: ejecución y consumo de barras en enemigos resistentes.
- `BossPhaseState`: fases, ventanas de vulnerabilidad, transición invulnerable y retención del 40 % de Postura.
- `AdaptiveEnemyCombat`: memoria de patrones observados y selección de tendencia configurada; todavía no constituye por sí sola una IA de combate completa.

## 6. Orden recomendado de corrección

1. Recuperar e incorporar la matriz final aprobada de la encuesta de estadísticas derivadas, incluidos todos sus límites. No volver a preguntar decisiones ya respondidas ni inventar valores que no estén disponibles.
2. Crear un catálogo normativo de estadísticas derivadas con identificador estable, unidad, fórmula, atributos contribuyentes, límites, redondeo y consumidores.
3. Resolver explícitamente Ruptura, crítico y evasión; y separar Estabilidad postural, Resistencia a la ruptura y Postura máxima.
4. Implementar un calculador central de estadísticas derivadas que consuma atributos, curvas y modificadores.
5. Conectar sus resultados a daño, defensa, Resonancia, recuperación, movilidad y capacidad de carga.
6. Unificar la autoridad de presión de Postura y corregir las contradicciones documentales identificadas.
7. Hacer direccional el desvío perfecto y añadir pruebas que demuestren que un enemigo no transfiere presión al jugador.
8. Añadir pruebas de integración de las estadísticas derivadas con los calculadores que las consumen.

## 7. Criterios de aceptación

La auditoría de estadísticas derivadas podrá cerrarse cuando:

- Cada una de las ocho estadísticas primarias tenga efectos explícitos, sin efectos secundarios implícitos.
- Cada estadística derivada tenga una única definición normativa.
- Las curvas y límites estén centralizados y versionados.
- Los valores derivados se calculen una sola vez por estado/configuración coherente y se suministren a los sistemas consumidores.
- Ninguna estadística duplique la función de otra.
- Atributos en 1, valores intermedios y 99 respeten monotonía, topes y unidades.
- Las reglas de Postura, bloqueo perfecto y conversión de daño no tengan contradicciones entre código, pruebas y documentos.
- Las pruebas de integración cubran jugador, enemigo normal, élite y jefe.

## 8. Conclusión

El dominio de atributos primarios y varias calculadoras de combate ya están construidos. La siguiente pieza fundacional es el **modelo central de estadísticas derivadas**. No conviene continuar conectando más sistemas de combate a valores introducidos manualmente en perfiles hasta que exista esa autoridad común.

Esta auditoría no cambia las reglas de juego aprobadas ni convierte parámetros de simulación en balance definitivo. Su propósito es impedir que la implementación se adelante o se desvíe del diseño.
