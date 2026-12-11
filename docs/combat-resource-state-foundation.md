# Fundamentos del estado de recursos de combate

**Estado:** recursos inmutables, aplicación de impactos, coordinación temporal, persistencia JSON y registro autoritativo de combatientes implementados. La máquina de estados de acciones y el scheduler siguen pendientes.

## 1. Vitalidad y Postura son recursos distintos

- Vitalidad representa la capacidad de supervivencia.
- Postura representa equilibrio/guardia y participa en ruptura y ejecución.

CombatantResourceState conserva ambos canales por separado. No calcula daño ni decide qué acción modifica los valores; recibe transiciones validadas desde las reglas de combate.

## 2. Vitalidad segmentada

VitalityTrack representa una secuencia ordenada de barras. Permite una barra para el jugador o enemigo normal y varias barras para enemigos resistentes y jefes, sin convertirlas en un único depósito agregado.

Invariantes:

- Cada barra tiene un identificador propio y un máximo positivo.
- Los identificadores de las barras son únicos.
- Solo la barra activa (la primera) puede estar parcialmente consumida.
- Las barras posteriores permanecen completas hasta que pasan a ser la barra activa.
- La barra activa se actualiza mediante una transición inmutable que valida su rango.
- Una barra solo puede retirarse cuando su valor actual es cero.
- Retirar la última barra produce una pista vacía que representa Vitalidad agotada.

No existe un máximo universal de barras. Los máximos y el número de barras se suministran por perfil de jugador o contenido del encuentro.

## 3. Creación autoritativa de recursos

CombatantResourceFactory recibe identidad y ResourceStatisticsContract. Si no se proporciona un perfil explícito, crea una barra de Vitalidad con el máximo derivado y Postura con su máximo derivado.

Los perfiles de enemigos y jefes pueden suministrar máximos de Vitalidad por barra y máximo de Postura sin aplicarles automáticamente el máximo de Vitalidad del jugador. Los identificadores de recurso se derivan de la identidad estable del combatiente y del índice de barra.

CombatantDefinition es la entrada de Application para el perfil de combate. CombatantRegistrationService reúne definición, estadísticas derivadas, recursos y almacén temporal. El detalle de integración se encuentra en player-combat-resource-integration-v1.md.

## 4. Postura

Postura se representa mediante un ResourcePool independiente y debe tener un identificador distinto al de cualquier barra de Vitalidad. Su valor se actualiza mediante transiciones inmutables validadas.

La recuperación temporal se coordina a través de CombatTemporalCoordinator y el reloj lógico. La presión recibida reduce la recuperación conforme a COMBAT-001. La Deuda de Impacto se mantiene junto a los recursos temporales y se descarga durante el pase temporal.

Las reglas de ruptura, desvío, ejecución y fases se aplican en sus respectivos coordinadores; no se esconden dentro del contenedor de recursos.

## 5. Estado temporal y persistencia

CombatTemporalState reúne identidad, Vitalidad segmentada, Postura actual, contrato de estadísticas de recursos, Deuda de Impacto, capacidad, tiempo de descarga, último instante lógico procesado, indicador de presión y revisión para commits condicionales.

ICombatTemporalStateStore ofrece registro, activación/desactivación, consulta, commit temporal y commit atómico de impactos. JsonCombatTemporalStateStore persiste el estado, checkpoint del reloj, IDs de impactos comprometidos y outbox.

La persistencia temporal no sustituye al guardado completo del personaje/mundo. Al cargar una partida, el sistema propietario debe reconstruir la definición de cada combatiente y adjuntarla al estado temporal restaurado.

## 6. Decisiones preservadas

- Vitalidad y Postura no se agregan en un único recurso.
- La cantidad de barras es específica del perfil.
- Retirar una barra agotada no equivale por sí mismo a retirar la entidad del mundo ni a registrar su derrota narrativa.
- El almacén temporal no es propietario de atributos permanentes, clase, progresión, equipo ni inventario.
- No se introduce regeneración pasiva de Vitalidad ni de energías.

## 7. Pruebas

Las pruebas cubren secuencia de barras, unicidad de identificadores, máximos positivos, actualización inmutable, retirada de barras agotadas, agotamiento total, separación Vitalidad/Postura, registro de perfiles y persistencia temporal.
