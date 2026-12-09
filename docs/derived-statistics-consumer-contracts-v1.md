# Catálogo de contratos de consumo de estadísticas derivadas — v1.0

**Estado:** especificación contractual inicial; pendiente de implementación progresiva de consumidores.  
**Autoridad de cálculo:** `DerivedStatisticsCalculator` / `DerivedStatsCurve.V1`.  
**Matriz:** `derived-statistics-authoritative-matrix.md`.  
**Balance y fórmulas:** `derived-statistics-balance-v1.md`.  
**Implementación:** `derived-statistics-implementation-v1.md`.

## 1. Propósito y alcance

Este documento define cómo deben consumir los subsistemas las 54 salidas de `DerivedStatisticsCalculator`. No cambia fórmulas, presupuestos, relaciones Principal/Secundaria, límites de diseño ni reglas de combate. No implementa todavía los consumidores que faltan.

El catálogo es la referencia contractual entre el snapshot de estadísticas y los sistemas de runtime. Cada consumidor debe depender únicamente de las salidas que necesita y no reconstruirlas desde los ocho atributos primarios.

## 2. Contrato común del snapshot

### 2.1 Entrada y salida

- Entrada de cálculo: `CharacterAttributes`, con los ocho atributos válidos entre 1 y 99.
- Salida: `DerivedStatisticsSnapshot` inmutable, completo y tipado.
- Cada valor se identifica por `DerivedStatisticId`, declara `DerivedStatisticUnit` y conserva la traza de contribuciones.
- La traza identifica atributo, rol Principal/Secundaria, presupuesto máximo, valor normalizado y contribución aplicada.
- El snapshot debe contener exactamente una entrada por cada identificador declarado. Los consumidores no deben construir snapshots parciales.

### 2.2 Semántica de unidades: no intercambiar escalas

| Unidad | Interpretación contractual |
|---|---|
| `VitalityPoints` | Puntos de Vitalidad. |
| `EnergyUnits` | Unidades de reserva energética. |
| `DefensePoints` | Puntos de defensa plana; se restan antes de mitigación porcentual. |
| `AbsorptionPercent` | Puntos porcentuales, por ejemplo 30 significa 30 %, no 0,30. |
| `ResistanceFraction` | Fracción decimal, por ejemplo 0,15 significa 15 %. |
| `PosturePoints` | Puntos de Postura. |
| `PercentPerSecond` | Puntos porcentuales de la Postura máxima por segundo; 8 significa 8 %/s. |
| `StructuralIndex` | Índice estructural adimensional; no es porcentaje ni puntos de Postura. |
| `RatingPoints` | Rating comparativo adimensional; no se suma directamente al daño. |
| `ResistanceRating` | Rating de resistencia a acumulación de estado. |
| `BuildUpRating` | Rating de acumulación ofensiva de estado. |
| `MetersPerSecond` | Velocidad en m/s. |
| `Meters` | Distancia/altura en metros. |
| `Multiplier` | Factor multiplicativo; 1,00 es referencia neutral. |
| `CapacityUnits` | Unidades abstractas de capacidad/peso del sistema de carga. |

**Regla obligatoria:** un adaptador debe validar la unidad antes de convertir o consumir un valor. No se permite inferir la unidad por el nombre de la propiedad ni aplicar conversiones silenciosas.

### 2.3 Reglas comunes de validación

1. Rechazar referencias nulas al snapshot.
2. Leer por `DerivedStatisticId`; no usar índices ni posiciones del diccionario.
3. Validar la unidad esperada antes de interpretar el número.
4. Rechazar valores no finitos (si el tipo numérico futuro lo permite), negativos cuando el contrato declare un mínimo cero, o valores fuera del rango contractual.
5. No volver a aplicar la curva `DerivedStatsCurve.V1` en el consumidor.
6. No volver a aplicar las contribuciones de atributos ni los presupuestos de la matriz.
7. Equipo, estados temporales, buffs/debuffs y perfiles de enemigo son capas externas: deben componerse en el punto de extensión autorizado, sin mutar el snapshot base.
8. El snapshot de jugador no define los máximos de enemigos, élites ni jefes. Estos conservan perfiles/arquetipos propios.
9. Un cambio de unidad, fórmula, rango o semántica requiere una versión contractual nueva y pruebas de compatibilidad; no se cambia silenciosamente `V1`.

## 3. Catálogo de los 54 contratos

Los rangos siguientes corresponden al dominio matemático de la curva y al balance v1.0 (atributos 0–99 para extremos de fórmula). Los personajes válidos en runtime usan atributos 1–99, por lo que sus valores reales no alcanzan necesariamente el extremo matemático inferior.

### 3.1 Recursos y reservas energéticas — 7 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `MaximumVitality` | VitalityPoints | 500–5.000 | Fábrica/estado de recursos del jugador | Máximo de la barra de Vitalidad del jugador. No se aplica como máximo universal a enemigos o jefes. |
| `MaximumAura` | EnergyUnits | 0–1.250 | Estado de reservas energéticas | Capacidad máxima de Aura. No rellena la reserva actual. |
| `MaximumMana` | EnergyUnits | 0–1.250 | Estado de reservas energéticas | Capacidad máxima de Maná. No rellena la reserva actual. |
| `MaximumPrana` | EnergyUnits | 0–1.250 | Estado de reservas energéticas | Capacidad máxima de Prana. No rellena la reserva actual. |
| `MaximumNaturalEnergy` | EnergyUnits | 0–625 | Estado de energía superior | Capacidad de Energía Natural; solo utilizable tras desbloqueo de su especialización. |
| `MaximumAstralPower` | EnergyUnits | 0–625 | Estado de energía superior | Capacidad de Poder Astral; solo utilizable tras desbloqueo de su especialización. |
| `MaximumAbyssalEnergy` | EnergyUnits | 0–625 | Estado de energía superior | Capacidad de Energía Abisal; solo utilizable tras desbloqueo de su especialización. |

Reglas:
- Aura, Maná y Prana son reservas independientes; no tienen regeneración pasiva.
- Aumentar el máximo no rellena automáticamente el valor actual.
- Las energías superiores usan el máximo definido por el calculador, pero su disponibilidad depende de la misión de especialización.
- La restauración en descanso/subida de nivel y el uso de consumibles pertenecen al ciclo de recursos, no a este calculador.
- La integración actual ya utiliza `MaximumVitality` para crear la barra del jugador. Aura, Maná, Prana y energías superiores aún no tienen aquí un contrato runtime integrado.
- `MaximumPosture` y `PostureRecoveryRate` se documentan en el grupo de Postura por pertenecer a la máquina de combate, aunque también intervienen en la inicialización de recursos.

### 3.2 Defensa plana y absorción — 12 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `PhysicalDefense` | DefensePoints | 0–150 | Pipeline defensivo | Defensa plana física; se resta una vez antes de mitigación. |
| `FireDefense` | DefensePoints | 0–60 | Pipeline defensivo | Defensa plana contra fuego. |
| `IceDefense` | DefensePoints | 0–60 | Pipeline defensivo | Defensa plana contra hielo. |
| `ElectricityDefense` | DefensePoints | 0–60 | Pipeline defensivo | Defensa plana contra electricidad. |
| `LightDefense` | DefensePoints | 0–60 | Pipeline defensivo | Defensa plana contra luz. |
| `DarknessDefense` | DefensePoints | 0–60 | Pipeline defensivo | Defensa plana contra oscuridad. |
| `PhysicalAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción física en puntos porcentuales. |
| `FireAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción de fuego en puntos porcentuales. |
| `IceAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción de hielo en puntos porcentuales. |
| `ElectricityAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción de electricidad en puntos porcentuales. |
| `LightAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción de luz en puntos porcentuales. |
| `DarknessAbsorption` | AbsorptionPercent | 0–30 | Pipeline defensivo | Absorción de oscuridad en puntos porcentuales. |

Contrato de cálculo defensivo:
1. Seleccionar el valor por tipo de daño; no sumar defensas de tipos distintos.
2. Aplicar defensa plana una sola vez: `max(0, potencia - defensa)`.
3. Componer resistencia porcentual y absorción porcentual como capas distintas, pero bajo el límite común de mitigación ordinaria del 60 % por tipo: `min(0,60; max(0; resistenciaTotal + absorcionTotal))`.
4. Aplicar vulnerabilidad una sola vez después de mitigación; inmunidad explícita sigue siendo una regla separada.
5. No convertir `AbsorptionPercent` en fracción dos veces. El adaptador debe convertir puntos porcentuales a fracción exactamente una vez al entrar al cálculo matemático.
6. No derivar defensa/absorción otra vez desde `CharacterAttributes`.

**Estado de integración actualizado:** `CombatImpactResolutionCoordinator` entrega `DefenseStatisticsContract` a `DefensiveDamageCalculator`. El cálculo aplica defensa plana derivada y absorción por componente, conserva resistencia estadística/equipo/estado como contribuciones separadas y respeta el límite ordinario conjunto del 60 %. No se debe reintroducir un cálculo duplicado desde atributos primarios cuando ya se dispone del contrato derivado.

Los cinco elementos derivados son fuego, hielo, electricidad, luz y oscuridad. Veneno, sangrado y congelamiento se modelan en los contratos de estados alterados; no inventar una sexta defensa plana/absorción elemental.

### 3.3 Postura, estabilidad y ruptura — 5 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `MaximumPosture` | PosturePoints | 100–275 | Estado de recursos y combate | Máximo de Postura; separado de Vitalidad y de resistencia física. |
| `PostureRecoveryRate` | PercentPerSecond | 5–8 %/s | Recuperación temporal de Postura | Tasa normal base sobre Postura máxima; bajo presión se utiliza una tasa fija de 0,5 %/s, sin bonificaciones de atributos. Ambas aplican la curva de Vitalidad de COMBAT-001. |
| `PostureStability` | StructuralIndex | 100–200 | Resonancia del impacto | Entrada estructural `S_t`; no es defensa plana, porcentaje ni Postura adicional. |
| `PostureBreakResistance` | ResistanceFraction | 0–0,15 | Etapa de tolerancia postural de Resonancia | Reduce solo la presión postural física ya asignada al receptor, después de Estabilidad. No afecta daño a Vitalidad ni COMBAT-007. |
| `PostureBreakPowerRating` | RatingPoints | 100–275 | Resonancia del impacto / presión ofensiva | Rating `R_a`; no se suma directamente al daño de Vitalidad. |

Reglas:
- COMBAT-001 sigue siendo la autoridad temporal de recuperación: tasa normal derivada de 5–8 %/s, tasa fija de 0,5 %/s bajo presión y penalización compuesta cuando Vitalidad cae por debajo del 80 %.
- `PostureRecoveryRate` se expresa como puntos porcentuales por segundo; el adaptador actual divide entre 100 para el cálculo temporal.
- `PostureStability` y `PostureBreakResistance` son etapas diferentes: estabilidad estructural primero, tolerancia final después.
- `PostureBreakPowerRating` representa capacidad de presión/ruptura, no daño directo.
- COMBAT-007 mantiene la conversión 1:1 proporcional entre daño directo a Vitalidad y Postura; no se reduce por resistencia a ruptura.
- La ejecución/Muertebendita sigue siendo una resolución separada.

**Integración actual:** `PlayerCombatResourceFactory` consume `MaximumVitality` y `MaximumPosture`; `DerivedPostureRecoveryCalculator` consume `PostureRecoveryRate` y adapta la unidad. Por tanto, tres contratos de este catálogo ya tienen un primer consumidor runtime; la integración sigue siendo parcial y debe someterse a las pruebas existentes al consolidar el contrato.

### 3.4 Estados alterados — 6 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `PoisonResistance` | ResistanceRating | 0–175 | Resolución defensiva de acumulación de veneno | Reduce la acumulación recibida; no concede inmunidad. |
| `BleedResistance` | ResistanceRating | 0–175 | Resolución defensiva de acumulación de sangrado | Reduce la acumulación recibida; no concede inmunidad. |
| `FreezeResistance` | ResistanceRating | 0–175 | Resolución defensiva de acumulación de congelamiento | Reduce la acumulación recibida; no concede inmunidad. |
| `PoisonBuildUp` | BuildUpRating | 0–175 | Aplicación ofensiva de veneno | Aumenta acumulación aplicada por el atacante. |
| `BleedBuildUp` | BuildUpRating | 0–175 | Aplicación ofensiva de sangrado | Aumenta acumulación aplicada por el atacante. |
| `FreezeBuildUp` | BuildUpRating | 0–175 | Aplicación ofensiva de congelamiento | Aumenta acumulación aplicada por el atacante. |

Reglas:
- Resistencia y acumulación son canales independientes; no se deben intercambiar.
- Acumulación recibida: `B_recibido = B_base × 200 / (200 + ResistanceRating)`.
- Acumulación aplicada: `B_aplicado = B_base × (1 + BuildUpRating / 175)`.
- Los ratings por atributo no conceden inmunidad. Umbrales, decaimiento, duración, daño periódico e inmunidades de contenido pertenecen al perfil de estado/objetivo.
- Daño periódico de estados no genera presión de Postura automáticamente.
- El multiplicador `NegativeStatusDurationMultiplier` se especifica en Artes y efectos porque es un modificador de duración recibido, no un rating de resistencia/acumulación.

### 3.5 Movilidad y desplazamiento — 6 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `MovementSpeed` | MetersPerSecond | 4,0–5,0 m/s | Locomoción | Velocidad base de movimiento antes de penalizaciones de carga/equipo. |
| `RunningSpeed` | MetersPerSecond | 6,5–8,125 m/s | Locomoción | Velocidad base de carrera antes de penalizaciones. |
| `DodgeSpeed` | MetersPerSecond | 7,0–9,1 m/s | Acción de esquiva | Velocidad de desplazamiento durante la esquiva. No concede i-frames. |
| `DodgeDistance` | Meters | 2,5–3,5 m | Acción de esquiva | Distancia de referencia; dirección y geometría siguen determinando si se evita el ataque. |
| `JumpSpeed` | MetersPerSecond | 4,95–5,94 m/s | Acción de salto | Velocidad vertical inicial de referencia del salto. |
| `JumpHeight` | Meters | aprox. 1,25–1,80 m | Acción/física de salto | Altura calculada desde velocidad inicial y gravedad de referencia 9,81 m/s². |

Reglas:
- Velocidad, distancia y altura son magnitudes distintas; no se pueden sustituir unas por otras.
- La esquiva no tiene invulnerabilidad: las hitboxes siguen activas. El resultado depende de abandonar trayectoria/radio.
- No existe estadística independiente de distancia horizontal de salto en la matriz aprobada.
- El movimiento real puede recibir modificadores de carga/equipo, que se aplican en el contrato de equipamiento, sin alterar este snapshot.
- El aterrizaje y las reglas de compatibilidad/cancelación pertenecen al validador de acciones, no a la estadística derivada.

### 3.6 Velocidad de acciones — 3 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `AttackSpeedMultiplier` | Multiplier | ×1,00–×1,50 | Timeline de ataques | Divide Startup, Active y Recovery por el factor; solo permite cancelaciones ya autorizadas en Startup/Active. |
| `ArtCastSpeedMultiplier` | Multiplier | ×1,00–×1,50 | Timeline de Artes | Reduce el tiempo de lanzamiento; no altera coste ni potencia. |
| `ActionRecoverySpeedMultiplier` | Multiplier | ×1,00–×1,50 | Ventanas de respuesta/recuperación | Amplía ventanas de entrada permitidas; no alarga el bloqueo ni retrasa ataques enemigos. |

Reglas:
- El multiplicador acelera una duración mediante `T_final = T_base / factor`; no se multiplica el tiempo por el factor.
- No autoriza cancelaciones que el contrato de acción prohíbe.
- No debe alterar las ventanas de ataque enemigas ni convertir acciones no cancelables en cancelables.

### 3.7 Ofensiva contextual y precisión — 3 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `CriticalDamageMultiplier` | Multiplier | ×1,50–×2,00 | Resolución de golpe crítico | Potencia del daño crítico; no es probabilidad de crítico. |
| `CounterAttackMultiplier` | Multiplier | ×1,25–×2,00 | Resolución de contraataque contextual | Multiplicador aplicado solo cuando la acción está clasificada como contraataque válido. |
| `AttackPrecisionMultiplier` | Multiplier | ×1,00–×1,30 | Apuntado/dispersión de ataques compatibles | Modifica precisión definida por contenido; no cambia hitboxes, colisiones ni alcance. |

Reglas:
- El poder físico/elemental base y el bono universal de Voluntad siguen siendo autoridad de `OffensiveDamageCalculator`; no se crean salidas duplicadas aquí.
- `CriticalDamageMultiplier` no sustituye la probabilidad de crítico.
- `CounterAttackMultiplier` no convierte un bloqueo/esquiva en contraataque automáticamente.
- La precisión no puede cambiar retroactivamente un resultado de contacto geométrico cuerpo a cuerpo.

### 3.8 Capacidad de carga — 4 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `MaximumCarryCapacity` | CapacityUnits | 60–150 | Inventario/equipamiento | Capacidad total disponible. |
| `WeaponCarryCapacity` | CapacityUnits | 25–65 | Validación de equipo | Límite de categoría de armas. |
| `ArmorCarryCapacity` | CapacityUnits | 30–70 | Validación de equipo | Límite de categoría de armaduras. |
| `AccessoryCarryCapacity` | CapacityUnits | 15–35 | Validación de equipo | Límite de categoría de accesorios. |

Reglas:
- Los límites total y por categoría se validan simultáneamente.
- La suma de límites por categoría puede superar el total; eso no aumenta la capacidad total.
- El peso de los objetos es dato de contenido y no escala con atributos.
- Umbrales de carga y penalizaciones se aplican después de calcular carga relativa. No se incorporan de nuevo a `MovementSpeed`, `RunningSpeed` o `DodgeDistance` del snapshot.
- Sobrecarga, restricciones de correr/esquivar/saltar y penalizaciones son responsabilidad del sistema de carga/locomoción.

### 3.9 Artes y efectos — 5 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `ArtPowerMultiplier` | Multiplier | ×1,00–×1,40 | Resolución de potencia de Artes | Factor derivado de Fuerza y Armonía; excluye deliberadamente el bono universal de Voluntad. |
| `ArtEnergyCostMultiplier` | Multiplier | ×0,80–×1,00 | Coste de reservas de Artes | Reduce coste energético; no incrementa daño. |
| `SpecialEffectPowerMultiplier` | Multiplier | ×1,00–×1,50 | Aplicación de efectos especiales | Potencia de efecto derivada de Voluntad y Armonía. |
| `AppliedEffectDurationMultiplier` | Multiplier | ×1,00–×1,50 | Duración de efectos aplicados | Modifica duración de efectos que aplica el actor, sujeto a límites de contenido. |
| `NegativeStatusDurationMultiplier` | Multiplier | ×0,80–×1,00 | Duración de estados negativos recibidos | Reduce la duración recibida por el actor; no debe confundirse con duración de efectos aplicados. |

Reglas:
- Voluntad aplica su bono universal de daño en la autoridad ofensiva existente; no volver a multiplicarlo dentro de `ArtPowerMultiplier`.
- `ArtEnergyCostMultiplier` se aplica al coste base una sola vez.
- `AppliedEffectDurationMultiplier` modifica efectos aplicados; `NegativeStatusDurationMultiplier` modifica estados negativos recibidos. Son direcciones opuestas.
- Los topes específicos de cada Arte/efecto siguen perteneciendo a datos de contenido.
- La velocidad de lanzamiento se consume desde `ArtCastSpeedMultiplier`, no desde `ArtPowerMultiplier`.

### 3.10 Exploración y recolección — 3 contratos

| ID | Unidad | Rango v1.0 | Consumidor autorizado | Interpretación |
|---|---|---:|---|---|
| `ItemDiscoveryMultiplier` | Multiplier | ×1,00–×1,20 | Generación/descubrimiento de objetos | Bono relativo de descubrimiento; no garantiza un objeto. |
| `MaterialDropChanceMultiplier` | Multiplier | ×1,00–×1,15 | Resolución de probabilidad de materiales | Multiplicador relativo de probabilidad, sujeto a máximo 100 %. |
| `GatheringEfficiencyMultiplier` | Multiplier | ×1,00–×1,20 | Actividades de recolección | Eficacia de recolección; no crea Almas ni sustituye datos de contenido. |

Reglas:
- Los tres valores se derivan de la media normalizada de los ocho atributos.
- Probabilidad final de materiales: `min(1, P_base × multiplicador)`.
- Rareza, tablas de botín, cantidades, tiempos y condiciones son responsabilidad del contenido.
- Recolección/crafteo no genera Almas, conforme a la economía aprobada.

## 4. Mapa de integración y estado actual

| Subsistema | Salidas | Estado observado |
|---|---|---|
| Recursos del jugador | `MaximumVitality`, `MaximumPosture` | Consumidas por `PlayerCombatResourceFactory`. |
| Recuperación de Postura | `PostureRecoveryRate` | Consumida por `DerivedPostureRecoveryCalculator`, con validación de unidad y conversión %/s a fracción. |
| Reservas energéticas | `MaximumAura`, `MaximumMana`, `MaximumPrana`, energías superiores | Contrato definido; integración pendiente. |
| Defensa | 12 salidas de defensa/absorción | Integradas en el coordinador central y consumidas por el calculador defensivo por componente. |
| Resonancia | `PostureStability`, `PostureBreakResistance`, `PostureBreakPowerRating` | Integradas como entradas del cálculo de Resonancia y de la resistencia posterior a la respuesta estructural. |
| Estados alterados | 6 ratings | Contrato definido; integración pendiente de verificar por consumidor. |
| Movilidad | 6 magnitudes | Contrato definido; integración pendiente. |
| Timeline de acciones | 3 multiplicadores de velocidad | Contrato definido; integración pendiente. |
| Ofensiva contextual | 3 multiplicadores | Contrato definido; enlazar con la autoridad ofensiva existente sin duplicar Voluntad. |
| Equipamiento/carga | 4 capacidades | Contrato definido; integración pendiente. |
| Artes/efectos | 5 multiplicadores | Contrato definido; integración pendiente. |
| Exploración/recolección | 3 multiplicadores | Contrato definido; integración pendiente. |

**Importante:** “contrato definido” no significa “todas las salidas están consumidas”. Los contratos de recursos, defensa, ofensiva y Resonancia ya tienen integraciones concretas; reservas energéticas, estados, movilidad, timeline, equipamiento y exploración todavía requieren conectar sus consumidores.

## 5. Contrato de versión y compatibilidad

La versión contractual inicial se identifica como `DerivedStatisticsConsumerContracts.V1` y depende de:
- `DerivedStatsCurve.V1`;
- `DerivedStatisticId` y `DerivedStatisticUnit` actuales;
- matriz autoritativa v1.0;
- fórmulas y límites de `derived-statistics-balance-v1.md`.

Se requiere una nueva versión si ocurre cualquiera de estos cambios:
- renombrar/eliminar/agregar un identificador;
- cambiar una unidad o su escala;
- cambiar fórmula, presupuesto, rango o semántica;
- cambiar el orden/etapa de aplicación de una salida;
- cambiar qué subsistema es autoridad de un cálculo.

No requiere nueva versión contractual un cambio interno del consumidor que mantenga entrada, unidad, resultado observable y reglas de validación.

## 6. Pruebas requeridas por contrato

Cada adaptador/consumidor debe tener, como mínimo:

1. **Unidad:** acepta la unidad declarada y rechaza otra unidad.
2. **Extremos:** valores mínimos/máximos documentados y valores cercanos.
3. **Neutralidad:** factor ×1,00 no altera el valor base; cero rating no añade efecto cuando así lo define la fórmula.
4. **Composición:** equipo/estado/bonos se aplican en la etapa correcta y una sola vez.
5. **No duplicación:** mutar una estadística no relacionada no cambia el resultado del consumidor.
6. **Autoridad:** comprobar que el consumidor no vuelve a calcular el valor desde atributos.
7. **Determinismo:** mismas entradas producen el mismo resultado.
8. **Compatibilidad:** tests que detecten cambios de ID, unidad, rango o versión.
9. **Separación de actor:** perfiles de jugador no se aplican accidentalmente a enemigos, élites o jefes.
10. **Integración:** pruebas del flujo real entre snapshot, adaptador y subsistema.

Las pruebas de integración deben cubrir jugador, enemigo normal, élite y jefe donde corresponda; el perfil del enemigo debe ser explícito y no inferido desde el snapshot del jugador.

## 7. Secuencia de implementación posterior

La implementación de consumidores se realizará por lotes pequeños, con PR y CI separados:

1. Revisar y cerrar el contrato de Recursos ya integrado; añadir Aura/Maná/Prana y energías superiores sin regeneración pasiva.
2. Defensa y absorción: migrar autoridad al snapshot, conservar defensa plana, resistencia, absorción, vulnerabilidad e inmunidad en etapas explícitas y respetar el límite común del 60 %.
3. Resonancia: conectar Estabilidad, Resistencia a ruptura y Potencia de ruptura, preservando la secuencia de etapas y COMBAT-007.
4. Movilidad: conectar movimiento, carrera, esquiva y salto; conservar esquiva sin i-frames.
5. Equipamiento: conectar límites total/por categoría y penalizaciones de carga.
6. Velocidad de acciones y ofensiva contextual: integrar los multiplicadores sin habilitar cancelaciones nuevas ni duplicar Voluntad.
7. Artes y efectos: potencia, coste, duración, estados negativos recibidos.
8. Estados alterados: resistencia y acumulación por separado.
9. Exploración y recolección.

Cada PR debe:
- modificar un único subsistema o lote cohesivo;
- actualizar este catálogo solo si se descubre una divergencia real y aprobada;
- añadir pruebas unitarias y de integración;
- ejecutar Restore, Build y Test;
- documentar archivos/consumidores migrados y los que siguen pendientes.

## 8. Criterio de cierre

El catálogo se considera completo como especificación cuando las 54 salidas tienen unidad, rango, semántica, consumidor autorizado, reglas de validación y pruebas requeridas documentadas. La integración global del calculador no se considera completa hasta que todos los consumidores reales estén conectados y validados.

No se autoriza en esta fase:
- cambiar la matriz de atributos;
- cambiar las curvas o fórmulas aprobadas;
- ampliar el alcance del calculador para incluir equipo o modificadores temporales;
- cambiar perfiles de enemigos/jefes;
- alterar reglas de combate o economía.


## 9. Infraestructura contractual implementada en código

La especificación anterior se materializa mediante:

- `DerivedValue<TUnit>`: envoltorio genérico cuyo tipo de unidad impide mezclar accidentalmente categorías distintas en las firmas de los consumidores.
- Marcadores de unidad: `VitalityPointsUnit`, `EnergyUnitsUnit`, `DefensePointsUnit`, `AbsorptionPercentUnit`, `ResistanceFractionUnit`, `PosturePointsUnit`, `PercentPerSecondUnit`, `StructuralIndexUnit`, `RatingPointsUnit`, `ResistanceRatingUnit`, `BuildUpRatingUnit`, `MetersPerSecondUnit`, `MetersUnit`, `MultiplierUnit` y `CapacityUnitsUnit`.
- Contratos inmutables por subsistema: `ResourceStatisticsContract`, `DefenseStatisticsContract`, `PostureResonanceStatisticsContract`, `AlteredStateStatisticsContract`, `MobilityStatisticsContract`, `ActionTimingStatisticsContract`, `OffensiveStatisticsContract`, `EquipmentCapacityStatisticsContract`, `ArtAndEffectStatisticsContract` y `ExplorationStatisticsContract`.
- `DerivedStatisticsContracts`: conjunto completo versionado que agrupa los diez contratos, pero no obliga a un consumidor a depender de todos.
- `DerivedStatisticsContractFactory`: proyección desde el snapshot autoritativo. Verifica cada identificador y su unidad antes de construir los contratos.

Los consumidores futuros deben recibir el contrato de su subsistema, no `CharacterAttributes` ni el snapshot completo cuando no lo necesiten. Las conversiones de unidad —por ejemplo, porcentaje por segundo a fracción temporal— se mantienen explícitas en adaptadores del consumidor.

**Límite deliberado:** la existencia de estos contratos no implementa todavía los consumidores ni sus reglas. No conecta automáticamente defensa, resonancia, movilidad, carga, ofensiva, Artes, estados alterados o exploración. Tampoco sustituye entradas contextuales de contenido, equipo, acciones o calibración que cada sistema documentado requiera. Esos contratos de entrada adicionales se incorporarán al diseñar cada integración, respetando sus documentos funcionales.

## 10. Criterio de cierre actualizado

La infraestructura de contratos de las 54 estadísticas se considera implementada cuando la fábrica, los diez contratos de subsistema y sus pruebas pasan CI. La integración de cada consumidor se considera completada únicamente cuando su sistema runtime recibe el contrato correspondiente y sus pruebas de integración validan el comportamiento completo.
