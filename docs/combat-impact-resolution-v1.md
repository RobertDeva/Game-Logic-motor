# Resolución integral de impactos de combate — v1

**Estado:** integración lógica de extremo a extremo implementada y fusionada en `main`; PR #13 y PR #14 tienen CI post-merge satisfactoria. La última validación post-merge de PR #14 completó 328/328 pruebas .NET 8.  
**Ámbito:** impactos de ataques normales, Artes de Combate y ataques enemigos.  
**Autoridad funcional:** `docs/combat-design-decisions.md`, especialmente COMBAT-002 y COMBAT-007; `docs/combat-mathematical-model.md`; `docs/derived-statistics-balance-v1.md`; `docs/posture-impact-resonance-model.md`.

## 1. Responsabilidad central

`CombatImpactResolutionCoordinator` es el único punto de coordinación del impacto. Orquesta calculadores especializados y la aplicación inmutable de recursos; no contiene sus fórmulas.

Orden del flujo:

1. Validar la respuesta defensiva frente a la definición del ataque y la ventana temporal suministrada por el sistema de acciones.
2. Calcular los componentes ofensivos.
3. Separar los componentes físicos bloqueados de los componentes que alcanzan las defensas.
4. Aplicar afinidad energética únicamente a componentes que declaren explícitamente las dos energías implicadas.
5. Aplicar los modificadores críticos/contraataque ya confirmados por el sistema responsable de elegibilidad.
6. Calcular defensa, resistencia, absorción, vulnerabilidad e inmunidad por componente.
7. Aplicar el límite de daño de la categoría correspondiente.
8. Aplicar daño efectivo a Vitalidad.
9. Convertir el daño directo realmente aplicado a presión de Postura según COMBAT-007.
10. Resolver la resonancia de los componentes físicos bloqueados, distribuir la presión y aplicar la resistencia derivada a la ruptura de Postura.
11. Aplicar las presiones resultantes a los estados inmutables de los combatientes.
12. Actualizar la Deuda de Impacto de los receptores y publicar los contratos finales a los consumidores.

Los contratos de resultados no se publican hasta que todos los cálculos y las transiciones de estado del impacto han terminado correctamente.

## 2. Componentes físicos y no físicos

La definición de cada componente declara si es físico.

- Sin bloqueo, todos los componentes siguen el flujo ofensivo → afinidad aplicable → defensa → Vitalidad.
- Con bloqueo normal o perfecto, los componentes físicos se desvían al modelo de resonancia; no se aplican como daño directo a Vitalidad.
- Los componentes elementales/no físicos atraviesan el bloqueo y se resuelven normalmente contra Vitalidad.
- El daño directo efectivo a Vitalidad, sea físico o elemental, produce presión de Postura según COMBAT-007.
- El daño físico bloqueado no usa la conversión Vitalidad→Postura: utiliza exclusivamente la resonancia del impacto.

Cada componente se procesa una sola vez. Un mismo componente físico no puede generar simultáneamente daño directo y presión de bloqueo.

## 3. Afinidad energética

La afinidad se aplica solo cuando el componente proporciona explícitamente la energía atacante y la energía defensora. La matriz conserva los multiplicadores y relaciones ya aprobados:

- ventaja: ×1,50;
- desventaja: ×0,75;
- relación recíproca: ×1,25 en ambos sentidos;
- neutral: ×1,00.

La matriz no completa relaciones no dibujadas. El resultado de afinidad se entrega como contrato independiente y el daño posterior entra al cálculo defensivo.

Los elementos (fuego, hielo, electricidad, luz y oscuridad) no se confunden con los seis tipos de energía de la matriz.

## 4. Defensa derivada

`DefensiveDamageCalculator` consume ahora el `DefenseStatisticsContract` cuando se proporciona en el contexto autoritativo del defensor.

Para los tipos reconocidos por la matriz derivada (`physical`, `fire`, `ice`, `electricity`, `light`, `darkness`):

- la defensa plana derivada se suma a la defensa plana configurada por el perfil de contenido;
- la absorción derivada, expresada en porcentaje, se convierte explícitamente a fracción;
- la resistencia estadística, de equipo y de estado se mantiene separada;
- con estadísticas derivadas presentes, la suma de resistencia y absorción ordinaria queda limitada al 60 %;
- vulnerabilidad e inmunidad permanecen como etapas explícitas.

Para tipos sin estadística derivada definida, el calculador no inventa defensa ni absorción: utiliza únicamente el perfil de resistencia configurado.

La curva de Resistencia y el límite de contribución estadística del 20 % por tipo permanecen como están definidos en el modelo v1.0. No se han cambiado sus fórmulas.

## 5. Bloqueo normal y bloqueo perfecto

La definición de respuesta del ataque declara si permite bloqueo normal y/o perfecto.

- Bloqueo normal: los tajos admitidos pueden bloquearse con cualquier arma; las estocadas requieren escudo.
- Bloqueo perfecto: solo puede admitirse para tajos y estocadas, con cualquier arma, y exige que el sistema de acciones confirme que la respuesta ocurrió dentro de la ventana correcta.
- Barridos, agarres y ataques de área no pueden bloquearse conforme a COMBAT-004.
- La unidad temporal y la amplitud concreta de la ventana no se inventan en esta fase: el coordinador recibe el resultado temporal ya validado.

El cálculo de resonancia usa el daño físico potencial, la Ruptura derivada del atacante, la firma del movimiento y el perfil estructural de cada receptor.

Distribución:
- bloqueo normal: 100 % al defensor;
- bloqueo perfecto del jugador: 10 % al jugador y 90 % al enemigo atacante;
- bloqueo perfecto del enemigo: 10 % al enemigo y 90 % descartado.

Cada receptor aplica su propia respuesta estructural y su `PostureBreakResistance` derivada después de esa respuesta. El 10/90 define la asignación del potencial de colisión; la presión final puede diferir de esa proporción por las características de los receptores.

La Deuda de Impacto se actualiza en los receptores que reciben presión. El 90 % descartado por un bloqueo perfecto enemigo no afecta ni genera deuda en el jugador.

El antiguo `PerfectDeflectResolver` y sus perfiles de mitigación/bonificación de Postura se han retirado: mantenían una resolución paralela incompatible con COMBAT-002. La resonancia es el cálculo especializado; `CombatImpactResolutionCoordinator` controla la elegibilidad, distribución y aplicación.

## 6. Conversión de Vitalidad a Postura

Después de la mitigación y de cualquier límite de categoría, se aplica el daño a la Vitalidad actual. La conversión usa **el daño que realmente alcanzó Vitalidad**, no el daño calculado que excedió la Vitalidad restante:

`Presión directa = Postura máxima × daño de Vitalidad aplicado / Vitalidad máxima total`

La conversión se calcula sobre la suma de los máximos de todas las barras. El daño que excede toda la Vitalidad disponible se informa como desbordamiento, pero no produce presión adicional.

La presión directa y la presión independiente de bloqueo se suman una sola vez antes de aplicar Postura. La presión de bloqueo del atacante, cuando existe, se aplica a su propio estado.

## 7. Límite de daño por categoría

El límite de 2.500 se aplica únicamente a la suma postmitigación de un golpe normal del jugador.

- `PlayerNormalAttack`: límite de 2.500.
- `PlayerCombatArt`: sin ese límite.
- `EnemyAttack`: sin ese límite.

El límite se aplica después de la defensa y antes de aplicar daño a Vitalidad. El resultado conserva tanto el daño anterior como el posterior al límite y marca si el límite intervino.

## 8. Críticos y contraataques: frontera explícita

El componente puede declarar `CriticalHitConfirmed` o `IsContextualCounterattack` únicamente cuando el sistema upstream haya validado esa condición.

- Si un crítico ya fue confirmado, se aplica el `CriticalDamageMultiplier` derivado al componente que alcanza Vitalidad.
- Por defecto, el crítico no aumenta la presión de Postura de un componente físico que fue bloqueado.
- Si un contraataque contextual ya fue validado, se aplica el `CounterAttackMultiplier` derivado.
- Este coordinador **no calcula probabilidad crítica ni decide por sí solo la ventana de contraataque**.

La probabilidad crítica propuesta en el modelo matemático aún no tiene una regla de balance/curva aprobada y no se inventa aquí. La elegibilidad temporal del contraataque posterior a esquivar un golpe vertical también permanece en el sistema de acciones.

## 9. Consumidores reales

`CombatImpactConsumerRegistration.Register` conecta explícitamente tres consumidores:

1. `CombatantCombatStateConsumer`: entrega el nuevo estado inmutable de Vitalidad/Postura y la Deuda de Impacto al propietario autoritativo del estado.
2. `MuertebenditaEligibilityConsumer`: informa si el combatiente quedó con Postura rota o Vitalidad agotada. No ejecuta Muertebendita automáticamente.
3. `CombatImpactEventConsumer`: publica el resultado completo a un adaptador de eventos de combate para que otros sistemas puedan reaccionar sin recalcular ni volver a aplicar el impacto.

Los tres consumidores dependen de interfaces de salida (`ICombatantCombatStateSink`, `IMuertebenditaEligibilitySink`, `ICombatImpactEventSink`). La implementación concreta de esos sinks corresponde al runtime que posee el estado de mundo. No se introduce un service locator ni se acopla el dominio a un motor gráfico.

Los resultados especializados de ofensiva, afinidad, defensa, resonancia y conversión directa también tienen rutas tipadas para consumidores adicionales.

## 10. Exclusiones y trabajo restante

Este flujo resuelve el impacto de combate una vez que el sistema de acciones ha determinado que existe un contacto válido y ha suministrado la respuesta defensiva y su resultado temporal.

No incluye todavía:

- detección de hitboxes, trayectorias o colisiones continuas del motor anfitrión;
- validación geométrica de esquivas, saltos y ataques de área;
- cálculo de probabilidad crítica;
- descubrimiento autónomo de oportunidades contextuales de contraataque;
- resolución de daño periódico, peligros ambientales y caídas de COMBAT-008;
- actualización temporal de Deuda de Impacto entre impactos (la función de decaimiento ya existe en el calculador y requiere integración con el tick);
- ejecución automática de Muertebendita, que sigue siendo una acción solicitada y validada aparte.

Estas exclusiones no impiden que el flujo de impacto de combate esté integrado; delimitan los sistemas upstream y los casos de interacción que requieren sus propios contratos.

## 11. Composición del runtime

En la raíz de composición de la aplicación:

1. Crear una instancia de `CalculationCoordinator`.
2. Registrar los sinks reales mediante `CombatImpactConsumerRegistration.Register(...)`.
3. Crear `CombatImpactResolutionCoordinator` con esa instancia.
4. Construir `CombatImpactResolutionRequest` desde snapshots autoritativos del atacante/defensor, estadísticas derivadas, definición de ataque, respuesta defensiva y perfiles de contenido.
5. Invocar `Resolve` una vez por impacto lógico.
6. El propietario del estado recibe las actualizaciones mediante los consumidores registrados.

El adaptador de Unity/Unreal solo deberá traducir hechos físicos y snapshots a estos contratos; no decidirá daño, mitigación, distribución de bloqueo ni Postura.
