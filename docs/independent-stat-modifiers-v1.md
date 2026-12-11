# Modificadores independientes de atributos — v1.0

**Estado:** modelo inmutable de modificadores y colección por definición de combatiente implementados. La evaluación y composición siguen deliberadamente pendientes hasta que se aprueben las reglas funcionales.

## 1. Separación de fuentes

`CharacterAttributes` continúa siendo la fuente de atributos permanentes. `DerivedStatisticsCalculator` produce el snapshot base puro. `StatModifier` describe un ajuste separado, con identidad, fuente, estadística objetivo, operación declarada y magnitud.

`StatModifierSet` permite agrupar descripciones inmutables sin modificar atributos ni valores derivados. `CombatantDefinition` puede transportar el conjunto recibido desde sus sistemas propietarios. El registro de combatientes no evalúa los modificadores ni altera los contratos estadísticos por ellos.

## 2. Contratos existentes

- `StatId` identifica una estadística por nombre estable.
- `StatValue` conserva valores base y efectivos sin calcular uno a partir del otro.
- `StatModifierOperation` declara el vocabulario inicial: plana, porcentaje aditivo, multiplicador y sustitución.
- `StatModifier` conserva ID, fuente, objetivo, operación y valor.
- `StatModifierSet` rechaza IDs duplicados y ofrece orden de almacenamiento determinista por identidad.

El orden de almacenamiento no es un orden de evaluación. Las operaciones son etiquetas declarativas, no una política matemática ya aprobada.

## 3. Decisiones no implementadas

No se decide todavía:

- el orden de aplicación de operaciones;
- si porcentajes se suman entre sí o se aplican secuencialmente;
- si varios modificadores se acumulan, excluyen, sustituyen o limitan;
- cómo se resuelven varios modificadores Override;
- caps mínimos/máximos;
- redondeo intermedio o final;
- prioridad, stacking groups o procedencia compuesta;
- duración, expiración, activación, pausa o eliminación.

El documento [statistics-and-modifiers-foundation.md](statistics-and-modifiers-foundation.md) establece expresamente que no debe escribirse un evaluador hasta que estas reglas estén respaldadas por el diseño funcional. Esta entrega respeta esa restricción.

## 4. Integración actual

`CombatantDefinition` acepta un `StatModifierSet` opcional para transportar los datos de sus propietarios. `CombatantRegistrationService` continúa proyectando únicamente el snapshot base del calculador. La colección no se persiste en el estado temporal de combate: el sistema propietario debe reconstruir la definición y sus modificadores al rehidratar.

## 5. Siguiente decisión

Antes de implementar el evaluador deben aprobarse orden, stacking, porcentajes, sustituciones, límites y redondeo. Después se podrá añadir un compositor separado que conserve el snapshot base y produzca una proyección efectiva trazable, sin mutar `CharacterAttributes`.
