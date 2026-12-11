# Catálogo versionado de perfiles de combatientes — v1.0

**Estado:** lector JSON v1 y perfiles inmutables implementados en PR #21; CI .NET 8 satisfactoria (363/363 pruebas). No se incluyen valores de balance de enemigos/jefes; el catálogo valida datos authored sin inventar contenido.

## 1. Separación de identidad y contenido

`CombatantProfile` representa un perfil reutilizable de contenido. No contiene `EntityId`, estado actual de recursos, revisión ni memoria de combate. `CreateDefinition(EntityId)` crea una definición runtime para una instancia concreta.

`ContentId` identifica el perfil con un nombre estable en minúsculas, por ejemplo `enemy.wolf`. `Version` identifica la revisión del perfil; `schemaVersion` identifica la estructura del documento JSON. Son versiones distintas y no deben confundirse.

## 2. Datos del perfil

Cada perfil declara:

- ID y versión de contenido;
- rol de combate;
- ocho atributos permanentes del perfil;
- capacidad y tiempo de descarga de Deuda de Impacto;
- máximos explícitos opcionales de barras de Vitalidad;
- máximo opcional de Postura;
- escudo y parámetros de absorción/alineación de guardia.

Los perfiles de jefe usan el rol `Enemy` existente; no se crea un rol de dominio nuevo. Una lista de barras vacía deja que `CombatantResourceFactory` derive una barra única, mientras que un perfil puede declarar varias.

## 3. Formato y validación

`JsonCombatantProfileCatalog` carga un documento con `schemaVersion: 1` y una colección `profiles`. Valida:

- versión de esquema soportada;
- IDs de contenido válidos y únicos;
- versión de perfil positiva;
- rol definido;
- atributos dentro de los invariantes de `CharacterAttributes`;
- capacidades, tiempos, barras y modificadores dentro de sus rangos válidos.

El catálogo es un snapshot inmutable ordenado por `ContentId`. Para recargar contenido se construye una nueva instancia y se sustituye el catálogo en el punto de composición; no hay recarga concurrente implícita.

No existía un formato de perfiles publicado anteriormente que requiriera migración. El esquema v1 queda explícito; cualquier cambio incompatible futuro debe introducir un nuevo schema version y un migrador antes de dejar de aceptar el formato anterior.

## 4. Límites

Este catálogo cubre únicamente perfiles de entrada al combate. No carga todavía armas, armaduras, habilidades, efectos, animaciones, hitboxes, misiones ni contenido del mundo. Tampoco define curvas automáticas diferenciadas de NPC: los ocho atributos y los máximos explícitos siguen siendo datos del perfil.

El catálogo no decide el balance. No se añaden perfiles reales de enemigo o jefe hasta que sus valores estén aprobados.

## 5. Pruebas

- Carga, orden determinista y construcción de una definición runtime.
- Perfiles con varias barras de Vitalidad y parámetros opcionales.
- Rechazo de esquema desconocido, IDs duplicados/inválidos, atributos fuera de rango y perfiles inexistentes.
