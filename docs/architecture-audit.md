# Auditoría arquitectónica del núcleo lógico

**Proyecto:** Mythical Exodus  
**Repositorio:** RobertDeva/Game-Logic-motor  
**Alcance:** estado real de la solución y próximos sistemas internos requeridos. Esta auditoría distingue contratos implementados de reglas de juego todavía pendientes.

## 1. Resultado ejecutivo

La solución mantiene cuatro proyectos: Domain, Application, Infrastructure y Headless, además del proyecto de pruebas. Desde la auditoría inicial se integraron el calculador central de estadísticas derivadas, contratos tipados de consumidores y un primer flujo integral de impactos de combate mediante `CombatImpactResolutionCoordinator`.

El núcleo ya resuelve el pipeline lógico de impactos de ataques normales, Artes de Combate y ataques enemigos, pero no constituye todavía un sistema de combate jugable completo: siguen pendientes la máquina de estados/cancelaciones de acciones, detección y validación geométrica de hitboxes, esquiva y salto espaciales, peligros ambientales/caídas, estados periódicos y conexión del reloj para recuperación y Deuda de Impacto.

## 2. Estado comprobado

| Área | Estado |
|---|---|
| Solución .NET 8 / C# 12 y CI | Configurados; CI ejecutada en commits recientes |
| Identidad, errores y resultados tipados | Implementados |
| Ciclo de vida de entidades | Implementado |
| Atributos primarios 1–99 | Implementados |
| Clases permanentes y nivel derivado del jugador | Implementados |
| Contratos de estadísticas y modificadores | Implementados; `DerivedStatisticsCalculator` produce 54 salidas tipadas y contratos para consumidores |
| Recursos acotados | Implementados |
| Vitalidad segmentada y Postura independiente | Implementadas; transiciones inmutables y aplicación de impactos precomputados disponibles |
| Reloj lógico y aleatoriedad determinista | Implementados en sus respectivos proyectos |
| Acciones y condiciones | Contratos genéricos, solicitudes y validación de combate implementados; resolución de consecuencias pendiente |
| Cálculo ofensivo | Integrado en `CombatImpactResolutionCoordinator`; afinidad se aplica por componente cuando se declaran energías; críticos solo se aplican con confirmación upstream |
| Cálculo defensivo | Integrado en el pipeline de impactos con defensa derivada, resistencia, absorción, vulnerabilidad e inmunidad por componente |
| Afinidades energéticas | Integradas en el pipeline de impactos por componente cuando la definición aporta ambas energías; se conserva la matriz dirigida y sus multiplicadores |
| Presión y recuperación de Postura | Conversión Vitalidad→Postura y Resonancia integradas en el pipeline central; recuperación pura y adaptador de estadísticas derivados disponibles. Falta conectar recuperación y descarga de Deuda al reloj lógico y calibrar perfiles |
| Muertebendita contra enemigos | Implementadas elegibilidad por ruptura o Vitalidad agotada y ejecución manual para enemigos normales/resistentes; validación espacial y presentación pendientes |
| Fases y transiciones de jefes | Implementadas 3–5 fases, pérdida permanente de barras, retención del 40 % de Postura y ventanas temporales configurables; IA adaptativa y gestión de impactos multibarra pendientes |
| Aplicación de daño a Vitalidad y presión a Postura | Integrada en `CombatImpactResolutionCoordinator`, con transiciones inmutables y consumidores tipados para estado, elegibilidad de Muertebendita y eventos |
| Sistema de resurrección del jugador | Flujo de dominio implementado: decisión voluntaria tras golpe mortal, consumo explícito de carga, debuff temporal configurable y expiración por reloj lógico, Game Over y retorno al último punto de descanso; aplicación de modificadores al cálculo efectivo y reubicación/carga del mundo corresponden a Application/host |
| Bloqueo perfecto | Integrado en un único coordinador de impactos; distribución 10/90 asimétrica y aplicación única probadas |
| Recuperación temporal / Deuda de Impacto | Cálculo disponible; conexión al reloj lógico pendiente |
| Ruptura y ejecución | Elegibilidad se publica a consumidores; la solicitud/ejecución de Muertebendita permanece como acción separada |
| Efectos y postacciones | Pendientes |
| Eventos y reacciones | Pendientes |
| Economía y progresión por almas | Pendientes en código |
| Ecosistemas, NPC, facciones y misiones | Pendientes en código |
| Persistencia y carga de contenido | Pendientes |
| Host Headless integrado | Pendiente |

## 3. Sistemas internos requeridos

### 3.1 Estado de dominio
Mantener identidad estable, ciclo de vida y objetos de valor inmutables. Las entidades de gameplay deben distinguir retirada de simulación, derrota, muerte narrativa y destrucción.

### 3.2 Estadísticas y recursos
Separar atributos base, estadísticas derivadas, modificadores y recursos actuales. Las políticas de cálculo, orden de modificadores, redondeo y límites deben ser explícitas y probadas.

### 3.3 Acciones y resolución
Diseñar un flujo común para solicitar, validar y resolver acciones. Debe producir rechazos tipados y resultados ordenados. Ataques, defensas, habilidades e interacciones pueden compartir infraestructura sin compartir reglas específicas.

### 3.4 Condiciones y requisitos
Las condiciones deben ser evaluadores explícitos y puros. No deben mutar el estado ni esconder costes. Una acción puede requerir varias condiciones y devolver todos los motivos de rechazo relevantes en orden determinista.

### 3.5 Efectos y postacciones
Gestionar efectos instantáneos y persistentes, duración, acumulación, fuente, objetivo, activación, expiración y eliminación. Las cadenas y múltiples postacciones anidadas requieren límites explícitos y protección contra ciclos.

### 3.6 Eventos y reacciones
Separar comandos (intenciones) de eventos (hechos ocurridos). Establecer orden, identidad, idempotencia, reentrancia y política de errores antes de adoptar un bus global.

### 3.7 Tiempo y simulación
Usar el reloj lógico inyectado y ticks explícitos. Ninguna regla de dominio debe depender de DateTime.Now ni de temporizadores de máquina.

### 3.8 Aplicación e infraestructura
Application coordina casos de uso y límites transaccionales. Infrastructure implementa puertos de persistencia y carga validada. Headless compone y ejecuta escenarios reproducibles.

## 4. Arquitectura objetivo

- **Domain:** entidades, objetos de valor, invariantes y reglas.
- **Application:** casos de uso, coordinación y puertos.
- **Infrastructure:** adaptadores de persistencia, contenido y servicios externos.
- **Headless:** composición, simulación y diagnóstico.

Dirección de dependencias:

```
Headless ─────► Application ─────► Domain
    │                ▲
    └────► Infrastructure ───────► Domain
```

No introducir ECS, event sourcing, un Event Bus global, framework DI complejo ni scripting antes de que las pruebas y necesidades reales lo justifiquen.

## 5. Orden de construcción

1. Contratos fundamentales.
2. Estado de dominio.
3. Completar la integración temporal (recuperación de Postura y descarga de Deuda), y conectar las respuestas espaciales, ventanas de acción, cancelaciones y ejecución al flujo común.
4. Efectos, eventos y postacciones.
5. Simulación temporal y coordinación de estados/efectos.
6. Casos de uso de Application.
7. Persistencia y contenido validado.
8. Host Headless y pruebas de integración.

Cada bloque debe aportar pruebas unitarias y, cuando corresponda, pruebas de integración antes de que el siguiente dependa de él.

## 6. Criterio de finalización

El núcleo será funcional cuando permita crear estado de juego sin motor gráfico, validar y resolver acciones determinísticamente, procesar efectos y eventos con orden definido, controlar tiempo y aleatoriedad, cargar datos validados, guardar y reconstruir estado versionado, y ejecutar escenarios completos desde Headless.
