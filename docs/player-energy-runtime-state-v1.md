# Estado runtime de energías del jugador — v1.0

**Estado (17 de diciembre de 2026):** modelo de dominio inmutable y servicio runtime revisionado implementados. La persistencia JSON v8 y su CAS corresponden al esquema/agregado legacy; el runtime modular SAVE-01 persiste los seis pools en la sección `player.energies` schema v1 del snapshot `.sav`.

## 1. Energías representadas

PlayerEnergyState conserva seis pools independientes:
- Aura;
- Maná;
- Prana;
- Energía Natural;
- Poder Astral;
- Energía Abisal.

Los máximos se reciben desde ResourceStatisticsContract, que proyecta las fórmulas ya existentes del calculador central. Este modelo no duplica ni altera fórmulas. Los máximos de las tres energías superiores siguen la regla matemática ya expresada por las estadísticas derivadas: una cuarta parte de la suma de los máximos de sus dos energías básicas componentes.

## 2. Estado inicial y desbloqueos

Aura, Maná y Prana comienzan desbloqueadas y llenas. Energía Natural, Poder Astral y Energía Abisal comienzan bloqueadas, con cantidad actual cero y máximo derivado ya conocido.

TryUnlock solo permite desbloquear una energía superior. Exige que el sistema externo de misiones/especialización confirme el desbloqueo y que entregue explícitamente la cantidad inicial. No se presume que una energía superior se desbloquee llena ni se crea una misión ficticia.

## 3. Operaciones

- TrySpend: descuenta una cantidad positiva de una energía desbloqueada; rechaza saldo insuficiente.
- TryRestoreFromConsumable: aplica una cantidad explícita; rechaza cantidades que excedan la capacidad disponible.
- TryRestoreAtRest: rellena al máximo todas las energías desbloqueadas; las bloqueadas permanecen en cero.
- TryReconfigure: después de cambiar atributos, recibe los seis máximos derivados y los seis valores actuales explícitos. No infiere si el jugador conserva cantidad absoluta, porcentaje, ni si se rellena o limita el recurso.

Todas las operaciones crean snapshots nuevos y avanzan una revisión. `PlayerEnergyStateService` es el límite de aplicación para gasto, restauración explícita, descanso autorizado y desbloqueo confirmado por misión. El repositorio solo permite crear el estado inicial; las transiciones posteriores usan compare-and-swap por revisión. No existe operación de regeneración pasiva.

En `HeadlessCombatRuntime`, `PlayerEnergies` expone únicamente `IPlayerEnergyStateReader`. Las mutaciones públicas disponibles son `SpendPlayerEnergy`, `RestorePlayerEnergyAtRest` y `UnlockPlayerSpecialization`; el servicio y el repositorio mutable permanecen internos. Descanso y desbloqueo requieren `IPlayerEnergyMutationAuthority` y fallan de forma cerrada si no hay autoridad. La interfaz no sustituye al adaptador del mundo: el host debe verificar el punto de descanso y la misión con sus fuentes autoritativas.

El desbloqueo recibe `initialCurrent` desde el host y la autoridad actual solo autoriza/deniega. Ese valor debe proceder de una regla confiable del host. El runtime modular ya ofrece bootstrap público mediante `CreatePlayerCharacter`, que crea el personaje, wallet y estado energético desde estadísticas derivadas en una transacción única. La restauración desde consumibles permanece interna hasta que exista una transacción de inventario que coordine consumo del objeto y restauración de energía. Los cambios de máximos siguen reservados a la transacción atómica de progresión.

## 4. Identidad y determinismo

Cada pool tiene un ResourceId determinista asociado al jugador y al tipo de energía. La restauración valida que los seis IDs pertenezcan al mismo jugador y que sean distintos. El estado es inmutable y no expone colecciones modificables.

## 5. Límites pendientes

La ruta legacy integra persistencia JSON v8, migración de guardados, mutaciones revisionadas y compare-and-swap con la transacción de progresión cuando existe estado. La ruta modular SAVE-01 exporta/restaura los seis pools mediante `player.energies` y los confirma con los demás dominios player-owned. Los límites funcionales de energía descritos a continuación siguen vigentes.
- adaptador de `IPlayerEnergyMutationAuthority` conectado al sistema real de misiones de especialización y a los puntos de descanso;
- política de inicialización/migración para partidas antiguas que ya contienen personajes pero carecen de estado energético;
- transacción de inventario que permita restaurar energía mediante consumibles sin separar el consumo del objeto y la restauración;
- acciones/Artes de Combate que consuman estos pools;
- reglas específicas de consumibles más allá de la restauración explícita y acotada.

La compra de atributo ya incluye PlayerEnergyState en el compare-and-swap cuando existe un estado persistido, de modo que el cambio de atributos, el coste de Almas, los máximos/cantidades de energía y el estado de combate se confirman juntos. Las partidas antiguas sin estado energético conservan compatibilidad y deben inicializarlo en un flujo explícito antes de depender de él.


## 6. Frontera pública del runtime y validación

La fachada pública de `HeadlessCombatRuntime` no expone `IPlayerEnergyStateRepository`; entrega un lector de solo lectura. El gasto pasa por el servicio revisionado. La restauración en descanso y el desbloqueo requieren la autoridad del host y se rechazan si esta no está disponible. La cobertura de integración comprueba que la fachada no puede convertirse al repositorio mutable y que las operaciones dependientes del mundo no mutan el estado cuando falta autoridad.

La interfaz de autoridad y las pruebas controladas no equivalen a una integración con el mundo. El runtime modular ya ofrece CreatePlayerCharacter, que calcula los máximos desde las estadísticas derivadas y crea personaje, wallet con saldo explícito y estado energético en un único snapshot. Las rutas legacy rechazan el comando. Para partidas antiguas sin estado energético aún falta una política de bootstrap/migración. La restauración de consumibles sigue sin exponerse hasta disponer de una transacción coordinada con inventario.
