# Límites de propiedad de datos — v1.0

**Estado:** catálogo de propiedad y guard de validación cubren personaje, combate, Almas y PlayerEnergyState en las rutas actuales, incluyendo PlayerEnergyStateService; pruebas de encapsulación y dependencias entre ensamblados activas.

## 1. Propiedad declarada

`CurrentDataOwnershipCatalog` declara un único propietario para cada clave autoritativa existente:

| Clave | Propietario |
|---|---|
| `character.identity` | `PlayerCharacter` |
| `character.class` | `PlayerCharacter` |
| `character.attributes` | `PlayerCharacter` |
| `character.lifecycle` | `PlayerCharacter` |
| `economy.souls` | `SoulWallet` |
| `player.energy` | `PlayerEnergyState` |
| `combat.participation` | `ICombatTemporalStateStore` |
| `combat.vitality` | `ICombatTemporalStateStore` |
| `combat.posture` | `ICombatTemporalStateStore` |
| `combat.impact-debt` | `ICombatTemporalStateStore` |
| `combat.logical-time` | `ICombatTemporalStateStore` |

La creación del registro rechaza claves duplicadas incluso si ambas declaraciones apuntan al mismo propietario.

## 2. Validación runtime

`DataOwnershipGuard` comprueba que el propietario esperado coincide con el registro. `CombatantRegistrationService` valida al construirse que los datos temporales que coordina pertenecen a `ICombatTemporalStateStore`; también vuelve a comprobar ese límite antes de cambiar la participación de un combatiente. La compra de atributo valida las cuatro claves de `PlayerCharacter`, `economy.souls` y, cuando existe estado de energía, `player.energy`. El commit compara revisiones de personaje, wallet, combate y energía, y valida que los seis máximos de energía coincidan con el contrato derivado actualizado. Se rechaza cualquier intento de cambiar clase, baseline inicial o ciclo de vida durante una operación que solo debe modificar atributos permanentes.

Las pruebas de arquitectura verifican además la dirección de referencias entre ensamblados: Domain no depende de otros ensamblados del producto; Application depende de Domain; Infrastructure depende de Application y Domain; Headless es la capa exterior de composición.

La wallet y PlayerEnergyState se mantienen inmutables y sus repositorios persisten snapshots por identidad. `PurchaseAttributePoint` valida los propietarios de wallet y energía; el store compara las revisiones de todos los participantes incluidos antes de confirmar el débito. Las mutaciones runtime de energía pasan por `PlayerEnergyStateService`, que valida `player.energy` y confirma con `TryUpdateEnergyState`; `SaveEnergyState` solo crea el estado inicial y no puede sobrescribirlo.

El guard es una comprobación de contratos arquitectónicos, no un sistema de permisos ni una sustitución de las API de dominio. La autoridad real continúa protegida por encapsulación: `PlayerCharacter` y `CombatTemporalState` no exponen setters públicos, y las mutaciones temporales se realizan a través de `ICombatTemporalStateStore`.

## 3. Criterio para nuevos dominios

No se agregan claves de equipo, inventario, habilidades, misiones o mundo hasta que exista su propietario real. Cuando aparezca un nuevo dominio, debe:

1. definir sus datos autoritativos;
2. declarar un único propietario;
3. exponer comandos/consultas en su API;
4. evitar setters públicos sobre snapshots compartidos;
5. añadir pruebas de propiedad y encapsulación;
6. integrarse con transacciones solo cuando una operación abarque varios dominios.

## 4. Límites

La validación runtime cubre los límites actuales de registro, actualización de perfiles, participación, compra de atributos y mutaciones de energía; estas últimas validan el propietario, snapshot esperado y revisión por CAS. Las pruebas de referencias detectan dependencias en la dirección incorrecta, pero no demuestran por sí solas que toda futura ruta de escritura respete la propiedad.

No existe interceptación global de escrituras y no debe añadirse una capa de permisos genérica para sustituir la encapsulación de dominio. Cada nuevo propietario debe incorporar sus comandos, guardas y pruebas de mutación explícitas.
