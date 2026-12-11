# Matriz autoritativa de atributos y estadísticas derivadas — Mythical Exodus

**Estado:** matriz funcional recuperada de la encuesta respondida por el usuario el 27 de noviembre de 2026.  
**Autoridad:** las relaciones y sus categorías Principal/Secundaria reproducen la respuesta original; no son inferencias de código.  
**Propósito:** servir como fuente normativa para implementar el cálculo de estadísticas derivadas. Este documento no inventa límites, coeficientes ni fórmulas que no estén aprobados.

**Parámetros numéricos activos:** los presupuestos, límites y fórmulas derivados de esta matriz están consolidados en [derived-statistics-balance-v1.md](derived-statistics-balance-v1.md). Este documento sigue siendo la autoridad exclusiva para las relaciones Principal/Secundaria; el documento de balance no puede alterar esa matriz.

## 1. Reglas generales confirmadas

- Existen ocho atributos: Vitalidad, Fuerza, Agilidad, Resistencia, Voluntad, Ruptura, Destreza y Armonía.
- Cada atributo del jugador tiene rango 0–99 en el modelo matemático de crecimiento.
- Cada relación atributo-estadística está clasificada como Principal o Secundaria.
- No se añadieron estadísticas mediante el campo «Otras estadísticas» de la encuesta.
- Una estadística puede recibir influencia de varios atributos y un atributo puede modificar varias estadísticas.
- Las curvas pueden ser especializadas por atributo y por estadística; no se debe imponer una curva única a todo el sistema.
- No existe regeneración automática de Vitalidad ni de energías.
- No existe una barra de resistencia física. Postura es un sistema independiente.
- El peso real de un objeto equipado no cambia con los atributos; lo que aumenta es la capacidad que el personaje puede soportar.
- La progresión del jugador y la escala de estadísticas de enemigos son sistemas independientes.

## 2. Matriz original de relaciones

La tabla enumera todas las selecciones de la encuesta. «Principal» y «Secundaria» deben mantenerse como categorías semánticas hasta que se definan sus parámetros numéricos por estadística. No se debe convertir automáticamente Principal en 10:1 ni asumir otra proporción.

### 2.1 Vitalidad

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Principal |
| Aura máxima | Principal |
| Defensa física | Principal |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción física | Principal |
| Absorción de fuego | Secundaria |
| Absorción de hielo | Secundaria |
| Absorción eléctrica | Secundaria |
| Absorción de luz | Secundaria |
| Absorción de oscuridad | Secundaria |
| Postura máxima | Principal |
| Recuperación de postura | Principal |
| Estabilidad postural | Principal |
| Resistencia a la ruptura de postura | Secundaria |
| Resistencia al veneno | Secundaria |
| Resistencia al sangrado | Secundaria |
| Acumulación de veneno | Secundaria |
| Acumulación de sangrado | Secundaria |
| Eficacia de recolección | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Descubrimiento de objetos | Secundaria |

### 2.2 Fuerza

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Aura máxima | Secundaria |
| Poder de ataque físico | Principal |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Defensa física | Secundaria |
| Estabilidad postural | Secundaria |
| Resistencia a la ruptura de postura | Secundaria |
| Resistencia al sangrado | Secundaria |
| Acumulación de sangrado | Secundaria |
| Capacidad máxima de carga | Principal |
| Capacidad de carga de armas | Principal |
| Capacidad de carga de armaduras | Principal |
| Capacidad de carga de accesorios | Principal |
| Potencia de Artes | Principal |
| Velocidad de ataque | Secundaria |
| Potencia de ruptura | Secundaria |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.3 Agilidad

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Prana máximo | Principal |
| Recuperación de postura | Secundaria |
| Resistencia al congelamiento | Secundaria |
| Acumulación de congelamiento | Secundaria |
| Velocidad de movimiento | Principal |
| Velocidad de carrera | Principal |
| Velocidad de esquiva | Principal |
| Distancia de esquiva | Principal |
| Velocidad de salto | Principal |
| Altura de salto | Principal |
| Velocidad de ataque | Principal |
| Velocidad de lanzamiento de Artes | Principal |
| Velocidad de recuperación de acciones | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.4 Resistencia

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Defensa física | Secundaria |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción física | Principal |
| Absorción de fuego | Principal |
| Absorción de hielo | Principal |
| Absorción eléctrica | Principal |
| Absorción de luz | Principal |
| Absorción de oscuridad | Principal |
| Postura máxima | Secundaria |
| Resistencia al veneno | Principal |
| Resistencia al sangrado | Principal |
| Resistencia al congelamiento | Principal |
| Acumulación de veneno | Principal |
| Acumulación de sangrado | Principal |
| Acumulación de congelamiento | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.5 Voluntad

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Maná máximo | Secundaria |
| Poder de ataque físico | Principal |
| Poder de ataque de fuego | Principal |
| Poder de ataque de hielo | Principal |
| Poder de ataque eléctrico | Principal |
| Poder de ataque de luz | Principal |
| Poder de ataque de oscuridad | Principal |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Resistencia al sangrado | Principal |
| Resistencia al veneno | Principal |
| Acumulación de veneno | Principal |
| Acumulación de sangrado | Principal |
| Capacidad máxima de carga | Principal |
| Potencia de Artes | Principal |
| Potencia de efectos especiales | Principal |
| Duración de efectos aplicados | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.6 Ruptura

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Poder de ataque crítico | Principal |
| Potencia de contraataque | Principal |
| Velocidad de esquiva | Principal |
| Distancia de esquiva | Principal |
| Precisión de ataques | Principal |
| Potencia de ruptura | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.7 Destreza

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Prana máximo | Secundaria |
| Poder de ataque físico | Principal |
| Estabilidad postural | Secundaria |
| Velocidad de ataque | Secundaria |
| Velocidad de lanzamiento de Artes | Secundaria |
| Velocidad de recuperación de acciones | Secundaria |
| Precisión de ataques | Principal |
| Potencia de ruptura | Principal |
| Eficacia de Artes | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

### 2.8 Armonía

| Estadística | Influencia |
|---|---|
| Vitalidad máxima | Secundaria |
| Maná máximo | Principal |
| Poder de ataque de fuego | Principal |
| Poder de ataque de hielo | Principal |
| Poder de ataque eléctrico | Principal |
| Poder de ataque de luz | Principal |
| Poder de ataque de oscuridad | Principal |
| Defensa contra fuego | Secundaria |
| Defensa contra hielo | Secundaria |
| Defensa contra electricidad | Secundaria |
| Defensa contra luz | Secundaria |
| Defensa contra oscuridad | Secundaria |
| Absorción de fuego | Principal |
| Absorción de hielo | Principal |
| Absorción eléctrica | Principal |
| Absorción de luz | Principal |
| Absorción de oscuridad | Principal |
| Potencia de Artes | Principal |
| Potencia de efectos especiales | Principal |
| Duración de efectos aplicados | Principal |
| Descubrimiento de objetos | Secundaria |
| Probabilidad de obtener materiales | Secundaria |
| Eficacia de recolección | Secundaria |

## 3. Decisiones y valores base recuperados

El punto de referencia matemático es un personaje hipotético con los ocho atributos en cero. Los valores base confirmados en la revisión más reciente son:

| Estadística | Valor base |
|---|---:|
| Vitalidad máxima | 500 PV |
| Poder de ataque físico básico | 25 |
| Postura máxima | 100 |
| Recuperación de Postura | 5 % por segundo |
| Capacidad máxima de carga | 60 unidades |
| Aura, Maná y Prana | 0 |
| Defensas | 0 |
| Absorciones | 0 % |
| Velocidades y multiplicadores | 1,00 |
| Potencias ofensivas restantes | 0 |
| Bonificaciones de exploración | 0 % |

Los valores anteriores de 100 PV como base y los máximos obtenidos simplemente duplicando el valor base quedaron superados por la revisión posterior.

## 4. Historial de curvas: no confundir tres modelos distintos

### 4.1 Curva normalizada anterior de tres tramos

Se conserva como antecedente matemático:

\[
F(A)=
\begin{cases}
\dfrac{3A}{139}, & 0\leq A\leq10\\[4pt]
\dfrac{2A+10}{139}, & 10<A\leq30\\[4pt]
1-\dfrac{(99-A)^2}{9591}, & 30<A\leq99
\end{cases}
\]

Esta curva llega a 1 en A=99. No debe asumirse que sea la curva final de todas las estadísticas, porque la revisión posterior propuso soft caps especializados.

### 4.2 Arquitectura posterior de soft caps para estadísticas derivadas

La orientación más reciente establece estos intervalos:

| Tramo | Comportamiento |
|---|---|
| 0–10 | Lineal inicial |
| 10–30 | Lineal con ritmo diferente |
| 30–60 | Rendimiento decreciente moderado |
| 60–80 | Rendimiento decreciente pronunciado |
| 80–99 | Crecimiento muy reducido |

Cada estadística tendrá su curva y sus puntos de rendimiento decreciente. Esta arquitectura todavía requiere funciones concretas, continuidad matemática, parámetros y simulaciones. No hay pendientes ni máximos finales aprobados para todas las estadísticas.

### 4.3 Curvas ofensivas v1.0 ya implementadas

El repositorio contiene una curva de escalado ofensivo versionada v1.0, con tramos 1–25, 26–50, 51–75 y 76–99, normalizada entre 0 y 1. Es una curva específica del cálculo ofensivo actual y no debe confundirse con la futura familia de curvas para estadísticas derivadas.

## 5. Antecedentes matemáticos que no son reglas vigentes

- Se propuso anteriormente una relación de ponderación Principal:Secundaria de 10:1. La revisión posterior dejó esa proporción sin confirmar.
- Se propuso un presupuesto común que limitaba el crecimiento a duplicar el valor base. La revisión posterior descartó esa restricción general.
- Los límites y presupuestos deben ser específicos por estadística y relación; no existe un presupuesto universal aprobado.
- Los 2.500 PV para Vitalidad 99 con los demás atributos en cero son un objetivo provisional de cálculo, no un máximo total aprobado.
- La propuesta anterior de 120 unidades de carga y 50 de ataque físico por duplicación de la base no son límites definitivos.
- La propuesta anterior de 10 %/s de recuperación de Postura no es un límite definitivo.

## 6. Estado de implementación — actualización 2026-12-09

> Esta sección sustituye la auditoría de implementación original de la matriz. Las filas antiguas que indicaban que no existía un calculador derivado describían un estado anterior a `DerivedStatisticsCalculator` y no deben utilizarse como diagnóstico actual.

| Área | Estado actual |
|---|---|
| Ocho atributos y curvas | Implementados; el calculador central consume atributos y curva derivada versionada |
| Cálculo central de estadísticas derivadas | Implementado: 54 salidas tipadas, unidades y trazabilidad Principal/Secundaria |
| Contratos de consumidores | Implementados y versionados por subsistema |
| Recursos del jugador | `MaximumVitality`, `MaximumPosture` y `PostureRecoveryRate` consumidos por la fábrica/adaptador de recursos |
| Defensa | Defensa plana y absorción derivadas integradas en el pipeline central, junto a resistencias de contenido y límite común del 60 % |
| Ofensiva | Calculador ofensivo y Voluntad integrados; críticos y contraataques solo aplican multiplicadores cuando el sistema upstream confirma el evento |
| Resonancia | Estabilidad, Ruptura y resistencia a ruptura consumidas por el pipeline de impacto |
| Recuperación de Postura | Tasa normal derivada disponible; bajo presión se usa el 10 % de la tasa normal individual. La recuperación temporal está conectada al reloj lógico; la integración con el scheduler real sigue pendiente |
| Reservas de Aura, Maná y Prana | Estadísticas derivadas disponibles en contratos; integración de reservas runtime pendiente |
| Movilidad, esquiva, salto y velocidades | Contratos derivados disponibles; integración con el sistema de acciones/movimiento pendiente |
| Capacidad de carga y equipamiento | Contratos derivados disponibles; integración con el subsistema de equipamiento pendiente |
| Artes, efectos y exploración | Contratos derivados disponibles; integración de consumidores por subsistema pendiente |

La matriz de este documento sigue siendo la autoridad normativa para las relaciones atributo→estadística. El estado de implementación debe actualizarse en `architecture-audit.md` y en los documentos de integración específicos; no se debe volver a utilizar esta sección como auditoría independiente.

## 7. Riesgos y decisiones de implementación necesarias

1. **Suma de influencias secundarias:** Descubrimiento, obtención de materiales y eficacia de recolección reciben influencia secundaria de los ocho atributos. Su fórmula debe impedir que la acumulación de contribuciones secundarias se convierta en una estrategia dominante involuntaria.
2. **Vitalidad máxima:** recibe influencia de los ocho atributos. Debe comprobarse tanto la especialización en Vitalidad como el aumento acumulado de los siete atributos secundarios.
3. **Principal y Secundaria:** se deben parametrizar por relación/estadística, sin codificar 10:1 como regla global.
4. **Estabilidad vs. resistencia a la ruptura:** Estabilidad interviene en la respuesta estructural por impacto del modelo de Resonancia; Resistencia a la ruptura necesita una función distinta y explícita en el proceso de ruptura.
5. **Ruptura:** la encuesta asigna Ruptura a crítico, contraataque, esquiva, precisión y potencia de ruptura. La implementación debe derivar cada salida por separado y respetar esos límites.
6. **Defensa vs. absorción:** conservar ambas estadísticas como salidas diferentes; no fusionarlas en un solo porcentaje.
7. **Velocidad y distancia:** no mezclar velocidades de ejecución con magnitudes espaciales. Cada una requiere unidades y límites adecuados.
8. **Energías:** Aura, Maná y Prana deben derivarse de sus relaciones exactas y conservar las reglas separadas de energías superiores.

## 8. Secuencia de trabajo

1. Tratar esta matriz como fuente normativa.
2. Definir contratos tipados para cada estadística derivada y su unidad.
3. Definir curvas y contribuciones específicas sin cambiar relaciones.
4. Implementar un calculador puro de estadísticas derivadas.
5. Conectar sus resultados a combate, recursos, movimiento, equipo y exploración.
6. Añadir pruebas de matriz completa: cada relación debe producir efecto y las no seleccionadas no deben producirlo.
7. Simular distribuciones especializadas, equilibradas, mínimas y máximas.
8. Validar objetivos provisionales y calibrar por separado las estadísticas de enemigos.
9. Solo entonces declarar cerrado el balance matemático.

## 9. Criterios de aceptación

- Las 8 listas de atributos coinciden con la encuesta original.
- Ninguna estadística o relación nueva se añade sin aprobación.
- Principal/Secundaria se conserva en los datos y no se reemplaza por una proporción inventada.
- Cada estadística tiene curva, límites, unidades y política de redondeo documentados.
- Las contribuciones de varios atributos son deterministas y auditables.
- Las curvas son monótonas y continuas en los puntos de transición.
- Los casos límite (atributos 0 y 99, combinación de ocho secundarios, y valores iniciales de clase) están cubiertos por pruebas.
- Las estadísticas derivadas se calculan una sola vez en una política central y sus consumidores no duplican contribuciones.
- El balance de enemigos permanece independiente del techo de atributos del jugador.
- Ningún objetivo provisional se presenta como límite definitivo sin simulación y aprobación.
