# Auditoría arquitectónica

**Fecha:** 29 de diciembre de 2026  
**Baseline funcional auditado:** 4e161416d84636e27e7f31194401e14af8c8b4f6; documentación integrada posteriormente en main  
**CI:** ejecución 52575153624 completada correctamente (Restore, Build, Test y benchmarks).

## Resultado

El núcleo lógico de Mythical Exodus ya tiene una base significativa de dominio, cálculo, combate headless, scheduler/admisión de acciones y persistencia modular SAVE-01. La cadena de PR #88, #89, #91, #92, #94 y #95 está integrada en main.

La nueva dirección arquitectónica es compatible, pero sus sistemas de locomoción y mundo aún no existen. La geometría actual es principalmente arma-cuerpo y arma-arma; no es una solución general de colisión de cuerpos contra obstáculos.

## Hallazgos prioritarios

1. **Colisión de locomoción pendiente:** no hay barrido general de cápsula contra caja/obstáculo, respuesta de movimiento ni deslizamiento iterativo.
2. **Locomoción parcial:** hay root motion y movimiento direccional continuo, pero no máquina de estados suelo/aire/pared/escalada/gancho/balanceo.
3. **Navegación ausente:** no hay grafo authored, A*, NavMesh ni evitación local de agentes.
4. **Simulación de mundo ausente:** el runtime actual es headless y centrado en combate; no existe pipeline general del mundo, Event Bus de producción ni persistencia espacial.
5. **Frontera de presentación parcial:** hay snapshots espaciales y outboxes específicos, pero no snapshot global de mundo ni contrato general para renderer.
6. **SAVE-01 integrado:** .sav conserva datos del jugador en límites seguros y descarta encuentros interrumpidos. Los constructores legacy siguen disponibles y no deben usarse para el runtime nuevo.
7. **Documentación reconciliada:** README, arquitectura, matriz de validación y contratos SAVE-01 se actualizaron para reflejar la integración. Los informes fechados del 13 y 17 de diciembre se conservan como registros históricos.

## Curso de acción

El siguiente paso es el Incremento 1: consulta headless de barrido de una forma de cuerpo contra un obstáculo sencillo, con primer instante de contacto y normal fiable. La respuesta de movimiento debe ser otro componente. Después se construirá locomoción contextual, luego grafo de movimiento y finalmente la tubería general del mundo.

El informe completo, con inventario, evidencia, brechas, riesgos y secuencia de implementación, está en [repository-architecture-audit-2026-12-29.md](repository-architecture-audit-2026-12-29.md).