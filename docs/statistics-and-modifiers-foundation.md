# Fundamentos de estadísticas y modificadores

**Proyecto:** Mythical Exodus  
**Estado:** contratos de almacenamiento, calculador central de estadísticas derivadas v1.0 y contratos tipados de consumidores implementados. La composición general de modificadores temporales/equipamiento sigue pendiente; los consumidores de recursos, defensa, ofensiva y Resonancia ya tienen integraciones específicas.

## 1. Separación del modelo

El dominio distingue tres conceptos:

- **Atributos primarios:** los ocho atributos del personaje, almacenados en `CharacterAttributes`.
- **Estadísticas:** valores identificados independientemente de los atributos primarios.
- **Modificadores:** descripciones inmutables de cambios asociados a una fuente y dirigidos a una estadística.

Una estadística no se calcula dentro de `CharacterAttributes`. Tampoco se asume que cada atributo corresponda a una sola estadística.

## 2. Contratos implementados

- `StatId`: identificador textual estable; rechaza valores vacíos y normaliza espacios exteriores.
- `StatValue`: conserva por separado el valor base y el efectivo. No calcula uno a partir del otro.
- `StatModifierOperation`: vocabulario inicial de operaciones: plana, porcentaje aditivo, multiplicador y sustitución.
- `StatModifier`: identidad propia, identidad de la fuente, estadística objetivo, operación y magnitud.

Se utiliza `decimal` para representar estos valores de dominio sin introducir NaN o infinito. La precisión final y el redondeo de fórmulas todavía deben definirse por regla de juego.

## 3. Calculador central de estadísticas derivadas

La derivación pura desde los ocho atributos se realiza mediante `DerivedStatisticsCalculator`, que produce un `DerivedStatisticsSnapshot` completo con 54 estadísticas tipadas, unidades y trazabilidad de contribuciones Principal/Secundaria. Su curva `DerivedStatsCurve.V1` está separada de la curva ofensiva `AttributeScalingCurveSet.Version1`.

La implementación y el alcance de sus pruebas se describen en [derived-statistics-implementation-v1.md](derived-statistics-implementation-v1.md). El calculador no compone todavía equipo, modificadores temporales ni estadísticas de enemigos.

## 4. Decisiones deliberadamente no implementadas

Estos contratos no deciden:

- cómo se calcula una estadística a partir de atributos, equipo u otros datos;
- el orden de aplicación de operaciones;
- si los modificadores se acumulan, se sustituyen, se excluyen o se limitan;
- si porcentajes se suman entre sí o se aplican secuencialmente;
- cómo se resuelven varios modificadores de sustitución;
- duración, expiración, activación, pausa o eliminación;
- prioridad, procedencia compuesta o interacción entre efectos;
- redondeo intermedio o final.

Los cuatro tipos de operación son vocabulario explícito, no una política de cálculo ya aprobada. No debe escribirse un evaluador hasta que las reglas anteriores estén respaldadas por el diseño funcional.

## 5. Identidad y ciclo de vida

Cada modificador tiene un identificador propio y un identificador de fuente. La fuente permite rastrear qué entidad originó el modificador, pero no implica que eliminarla retire automáticamente el modificador. Esa relación se definirá junto con el sistema de efectos y su ciclo de vida.

No se introduce duración en este contrato. Los modificadores permanentes y temporales requieren reglas explícitas de expiración y eliminación, integradas con el reloj lógico existente.

## 6. Pruebas

Las pruebas cubren validación de identificadores, conservación independiente de valores base/efectivo, identidad y procedencia del modificador, y rechazo de operaciones desconocidas.
