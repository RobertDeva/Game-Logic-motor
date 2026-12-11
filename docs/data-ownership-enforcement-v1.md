# Límites de propiedad de datos — v1.0

**Estado:** catálogo de propiedad, guard de validación y pruebas de encapsulación implementados en PR #22; CI .NET 8 satisfactoria (366/366 pruebas).

## 1. Propiedad declarada

`CurrentDataOwnershipCatalog` declara un único propietario para cada clave autoritativa existente:

| Clave | Propietario |
|---|---|
| `character.identity` | `PlayerCharacter` |
| `character.class` | `PlayerCharacter` |
| `character.attributes` | `PlayerCharacter` |
| `character.lifecycle` | `PlayerCharacter` |
| `combat.participation` | `ICombatTemporalStateStore` |
| `combat.vitality` | `ICombatTemporalStateStore` |
| `combat.posture` | `ICombatTemporalStateStore` |
| `combat.impact-debt` | `ICombatTemporalStateStore` |
| `combat.logical-time` | `ICombatTemporalStateStore` |

La creación del registro rechaza claves duplicadas incluso si ambas declaraciones apuntan al mismo propietario.

## 2. Validación runtime

`DataOwnershipGuard` comprueba que el propietario esperado coincide con el registro. `CombatantRegistrationService` valida al construirse que todos los datos temporales que coordina pertenecen a `ICombatTemporalStateStore` y comprueba la propiedad de atributos permanentes al ejecutar la actualización conjunta jugador+combate.

El guard es una comprobación de contratos arquitectónicos, no un sistema de permisos ni una sustitución de las API de dominio. La autoridad real continúa protegida por encapsulación: `PlayerCharacter` y `CombatTemporalState` no exponen setters públicos, y las mutaciones temporales se realizan a través de `ICombatTemporalStateStore`.

## 3. Criterio para nuevos dominios

No se agregan claves de equipo, inventario, habilidades, energías, misiones o mundo hasta que exista su propietario real. Cuando aparezca un nuevo dominio, debe:

1. definir sus datos autoritativos;
2. declarar un único propietario;
3. exponer comandos/consultas en su API;
4. evitar setters públicos sobre snapshots compartidos;
5. añadir pruebas de propiedad y encapsulación;
6. integrarse con transacciones solo cuando una operación abarque varios dominios.

## 4. Límites

La validación runtime cubre los límites actuales de registro y actualización de combatientes. No intercepta por sí sola todas las escrituras del repositorio ni sustituye las pruebas de dependencias entre ensamblados. Las futuras áreas deben incorporarse explícitamente.
