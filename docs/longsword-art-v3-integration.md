# Integración del arte de espada larga v3.0

**Estado:** catálogo de contenido y contratos de dominio incorporados en la rama de integración. El scheduler, la máquina de estados de acciones, las consultas geométricas y la resolución física siguen siendo fases posteriores.

## Autoridad de diseño

La fuente normativa es *Arte_Espada_Larga_Mythical_Exodus_Definitivo_v3.pdf*, versión 3.0, 13 de diciembre de 2026. El contenido se representa en `content/weapon-arts/longsword.v1.json`; el lector valida el esquema y crea definiciones inmutables de dominio.

La disciplina pertenece al **Espadachín Mágico**. Se incluyen seis guardias, 32 perfiles cuantificados, siete técnicas originales, siete perfiles de locomoción, geometría de referencia y reglas de transición. La media espada queda excluida de esta versión.

## Contrato lógico registrado

- Unidades espaciales en metros; ejes locales +X derecha, +Y arriba y +Z delante.
- Simulación lógica fija de 60 Hz. Duraciones en milisegundos se convierten a ticks mediante redondeo al tick más próximo.
- Los perfiles contienen ventanas activas normalizadas, desplazamiento de raíz, objetivos, resultados de Vitalidad/Postura y recuperación.
- Cruz del Horizonte conserva dos ventanas de impacto independientes.
- Corte de la Apertura conserva su multiplicador contextual; no reemplaza las reglas globales de afinidad, armadura o defensa.
- Ninguna acción consume stamina.
- Los identificadores de contenido son estables y no dependen de localización.
- Los datos son inmutables después de cargarse; una actualización sustituye el snapshot completo del catálogo.

## Geometría y validación pendientes

El archivo JSON registra las dimensiones de arma, radios de referencia, tolerancias, velocidades mínimas, geometría de bloqueo perfecto, umbrales de interrupción y perfiles de locomoción. Su presencia en el catálogo **no significa** que el motor ya detecte contactos.

La siguiente fase técnica debe implementar, en este orden:

1. Runtime determinista de acciones y fases a 60 Hz, con cancelaciones y compromiso.
2. Snapshots de pose y trayectorias de arma independientes de cualquier motor gráfico.
3. Consultas geométricas barridas para hoja, punta, guarda y pomo; subpasos cuando la punta se desplace más de 0.08 m por tick.
4. Registro de contacto por objetivo/acción, separación mínima de 0.08 m para rearmar contacto y prevención de impactos duplicados.
5. Integración con `CombatImpactResolutionCoordinator` y `CombatResourceImpactApplier`, preservando los canales separados de Vitalidad y Postura.
6. Grafo de transiciones que exija estado real de salida y contacto persistente; nunca iniciar una técnica especial desde una pose abstracta.
7. Pruebas deterministas, de distancia, ventanas, cancelación, bloqueo perfecto, contacto, entorno y múltiples barras.

## Límites

Los valores cuantitativos son la baseline normativa v3.0. No se deben alterar sin registrar motivo, escenario, valor anterior y valor nuevo. No se afirma que estén balanceados por pruebas de juego. El catálogo y sus pruebas verifican carga, estructura y preservación de datos; no certifican todavía el combate en ejecución.
