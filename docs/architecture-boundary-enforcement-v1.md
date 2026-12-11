# Verificación de límites arquitectónicos — v1.0

**Estado:** pruebas automatizadas de dependencias entre ensamblados y validaciones de propiedad para las rutas actuales de escritura.

## 1. Dirección de dependencias verificada

Las pruebas inspeccionan las referencias reales de los ensamblados compilados y restringen las dependencias internas del producto:

| Ensamblado | Referencias internas permitidas |
|---|---|
| MythicalExodus.Domain | Ninguna |
| MythicalExodus.Application | MythicalExodus.Domain |
| MythicalExodus.Infrastructure | MythicalExodus.Application y MythicalExodus.Domain |
| MythicalExodus.Headless | Application, Domain e Infrastructure |

Esto protege la regla de que Domain no conoce Application, persistencia ni host; Application coordina casos de uso sobre Domain; Infrastructure implementa adaptadores; y Headless compone las capas exteriores.

## 2. Límites de escritura comprobados

CombatantRegistrationService verifica las claves de propiedad del estado temporal antes de registrar, rehidratar, actualizar o cambiar la participación de combatientes. La operación de progresión verifica identidad, clase, baseline inicial, atributos y ciclo de vida; valida propietario y snapshots de wallet, combate y, cuando existe, PlayerEnergyState. Solo los atributos permanentes pueden cambiar dentro de esa operación; los valores actuales de recursos y energías deben suministrarse explícitamente.

Las mutaciones runtime de energía usan `PlayerEnergyStateService` y `TryUpdateEnergyState` con compare-and-swap; los máximos solo cambian mediante la transacción de progresión. Los cambios de capacidad de recursos siguen requiriendo una transición explícita y revisionada. La capa de combate no se convierte en propietaria de los atributos permanentes.

## 3. Criterios para ampliar la cobertura

Cada nuevo dominio debe añadir:

1. un propietario concreto y único;
2. una API de comandos que encapsule sus mutaciones;
3. una entrada explícita en el catálogo de propiedad;
4. pruebas de invariantes y ausencia de setters públicos en snapshots autoritativos;
5. pruebas de transacción si una operación cambia más de un propietario;
6. persistencia/restauración versionada cuando su estado sea durable.

## 4. Lo que estas pruebas no garantizan

Las pruebas de referencias no detectan todas las dependencias semánticas ni sustituyen revisión de diseño. El catálogo no intercepta escrituras arbitrarias. Los dominios todavía inexistentes (equipo, inventario, habilidades, misiones y mundo) no reciben propietarios ficticios ni se declaran cubiertos.
