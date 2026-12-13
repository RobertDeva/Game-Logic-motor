# Modelo de Resonancia del Impacto y Deuda de Impacto

**Proyecto:** Mythical Exodus  
**Versión:** 1.0 — propuesta matemática de referencia para simulación  
**Estado:** el cálculo de Resonancia está integrado en `CombatImpactResolutionCoordinator`. La coordinación temporal de recuperación de Postura y descarga de Deuda está implementada mediante `CombatTemporalCoordinator` y `ICombatTemporalStateStore`, con pruebas automatizadas. `JsonCombatTemporalStateStore` aporta persistencia durable por archivo con reemplazo atómico dentro de una instancia. El host headless y el scheduler están compuestos; la integración de entradas, la geometría física, la validación amplia y la calibración jugable siguen pendientes.  
**Autoría matemática:** modelo diseñado para el proyecto a partir de sus reglas funcionales.  
**Autoridad:** este documento sustituye las fórmulas genéricas anteriores de presión por bloqueo de `combat-mathematical-model.md` (§§ 8–9) y `posture-pressure-and-recovery.md`. Las reglas funcionales confirmadas prevalecen sobre cualquier parámetro de esta propuesta.

## 1. Objetivo

Resolver la presión postural de un bloqueo sin reducir el sistema a una cadena de multiplicadores lineales independientes. El resultado debe considerar el impacto físico, la Ruptura derivada del atacante, la Estabilidad postural derivada de cada receptor, el equipo, la geometría del contacto, la ejecución defensiva y los impactos anteriores.

El modelo utiliza una respuesta logarítmica en el espacio de impacto y una respuesta no lineal de absorción estructural. La presión no tiene un máximo artificial por golpe. La Postura acumulada del personaje conserva su límite propio.

## 2. Reglas funcionales que el cálculo debe respetar

1. El bloqueo con armas o escudos solo interactúa con el componente **físico** de un ataque.
2. El componente **elemental** atraviesa el bloqueo y se resuelve directamente contra Vitalidad.
3. El daño elemental efectivo a Vitalidad genera presión postural mediante la conversión proporcional 1:1 por porcentaje de Vitalidad máxima:
   
   \[
   P_V=P_{max,obj}\frac{D_{V,efectivo}}{V_{max,obj}}
   \]
   
   La naturaleza elemental no cambia esta conversión. El daño periódico de veneno, sangrado u otros estados no genera automáticamente presión, salvo regla explícita.
4. El componente físico bloqueado no usa la conversión de Vitalidad: utiliza el Modelo de Resonancia del Impacto.
5. Los ataques mixtos se separan por componente. El físico se bloquea; el elemental llega a Vitalidad. No se duplica un mismo componente en ambos canales.
6. No existe límite artificial de presión por impacto. La capacidad máxima de Postura individual continúa siendo de hasta 2.000 puntos.
7. Jugador y enemigos pueden ejecutar bloqueos perfectos.
8. En bloqueo perfecto del jugador, se asigna el 10 % al jugador defensor y el 90 % al enemigo atacante.
9. En bloqueo perfecto de un enemigo, se asigna el 10 % al enemigo defensor y el 90 % se descarta por completo: no afecta al jugador ni se transfiere a otro objetivo.
10. El bloqueo perfecto cambia el destino de la presión, no crea energía adicional. Se calcula una única presión de colisión y luego se distribuye.

## 3. Magnitudes de entrada

Todas las estadísticas de combate se obtienen de **estadísticas derivadas**, nunca directamente de los ocho atributos primarios.

| Símbolo | Significado | Unidad / dominio |
|---|---|---|
| \(D_F\) | Daño físico potencial del ataque, después del escalado ofensivo y antes de la resolución del bloqueo | puntos de daño |
| \(D_{ref}\) | Daño físico de referencia para normalizar el perfil de encuentro | puntos de daño, positivo |
| \(R_a\) | Ruptura efectiva derivada del atacante | puntos de estadística, positivo |
| \(R_{ref}\) | Ruptura de referencia del perfil de calibración | puntos, positivo |
| \(S_t\) | Estabilidad postural derivada del receptor | puntos de estadística, positivo |
| \(S_{ref}\) | Estabilidad de referencia del perfil de calibración | puntos, positivo |
| \(A_m\) | Firma de impacto del movimiento: concentración, contundencia, penetración o torsión configurada para el ataque | índice adimensional, logarítmico |
| \(H_e\) | Aporte de manejo/absorción del equipo del receptor | índice adimensional, logarítmico |
| \(H_g\) | Aporte de alineación y calidad estructural de la guardia | índice adimensional, logarítmico |
| \(B_t\) | Deuda de Impacto actual del receptor | valor interno entre 0 y 1, sin interfaz |
| \(P_{ref}\) | Presión postural de referencia para un impacto de referencia | puntos de Postura |

Los valores de referencia son parámetros de calibración por banda de encuentro o escala de contenido. No se deben copiar automáticamente del jugador a un jefe: cada perfil debe conservar coherencia entre daño, Ruptura, Estabilidad y Postura.

## 4. Fase I — Potencial de colisión

La potencia de colisión combina daño físico, Ruptura y firma del movimiento dentro de una respuesta logarítmica:

\[
\boxed{
P_C=\frac{P_{ref}}{\ln 2}
\ln\left[
1+
\frac{D_F}{D_{ref}}
\left(\frac{R_a}{R_{ref}}\right)^{\alpha}
e^{A_m}
\right]
}
\]

Parámetro inicial de diseño:

\[
\alpha=0.85
\]

Interpretación:

- Duplicar el daño físico aumenta la presión, pero con rendimientos decrecientes.
- Aumentar Ruptura aumenta la capacidad de transmitir el impacto, también con rendimientos decrecientes.
- Un movimiento contundente, concentrado o con gran torsión puede tener una firma \(A_m\) mayor que un contacto ligero o deslizante.
- La función logarítmica no impone un techo: la presión sigue creciendo para entradas mayores, pero no de forma explosiva.
- Si \(D_F=0\), entonces \(P_C=0\).
- Con \(D_F=D_{ref}\), \(R_a=R_{ref}\) y \(A_m=0\), se obtiene exactamente \(P_C=P_{ref}\).

\(P_C\) es la presión potencial de la colisión antes de distribuirla entre los receptores y antes de que cada receptor aplique su propia capacidad de absorción.

## 5. Fase II — Respuesta estructural del receptor

La capacidad de absorber el impacto se construye a partir de Estabilidad postural derivada, equipo, alineación y Deuda de Impacto:

\[
S_{ef}=S_t\,e^{H_e+H_g-\lambda B_t}
\]

Parámetro inicial:

\[
\lambda=0.60
\]

La función de respuesta estructural es:

\[
\boxed{
\Psi(S_{ef})=
\frac{2}{1+\left(\frac{S_{ef}}{S_{ref}}\right)^\nu}
}
\]

Parámetro inicial:

\[
\nu=1.35
\]

La presión que recibe un objetivo tras la asignación es:

\[
P_{recibida}=P_{asignada}\,\Psi(S_{ef})
\]

Propiedades:

- Con estabilidad efectiva igual a la referencia, \(\Psi=1\).
- Una estabilidad mayor reduce la presión recibida.
- Una estabilidad menor aumenta la presión recibida.
- El equipo protector y una guardia bien alineada aumentan \(S_{ef}\).
- Una Deuda de Impacto alta reduce temporalmente \(S_{ef}\), haciendo que los impactos posteriores sean más difíciles de absorber.
- La respuesta no impone un techo a la presión; la Postura máxima del personaje sigue siendo el límite de acumulación del recurso.

\(H_e\) y \(H_g\) se expresan en escala logarítmica para que sus contribuciones se puedan componer sin encadenar multiplicadores lineales arbitrarios. Los perfiles de armas, escudos, materiales, guardias y técnicas deben proporcionar estos índices mediante datos configurables.

## 6. Fase III — Distribución de bloqueos

Primero se calcula \(P_C\). Después se asigna la fracción funcional correspondiente. Finalmente, cada receptor aplica su propia función \(\Psi\).

### Bloqueo normal

\[
P_{asignada,defensor}=1.00P_C
\]

\[
P_{asignada,atacante}=0
\]

El defensor recibe el resultado de su propia respuesta estructural. El atacante no recibe presión por un bloqueo normal.

### Bloqueo perfecto del jugador

\[
P_{asignada,jugador}=0.10P_C
\]

\[
P_{asignada,enemigo}=0.90P_C
\]

Cada uno de los dos objetivos aplica su propia Estabilidad postural efectiva, equipo y Deuda de Impacto al porcentaje que recibió.

### Bloqueo perfecto de un enemigo

\[
P_{asignada,enemigo}=0.10P_C
\]

\[
P_{asignada,jugador}=0
\]

El 90 % restante se descarta. No se convierte en daño, no se transfiere y no genera Deuda de Impacto en el jugador.

**Convención importante:** 10/90 describe la asignación exacta del potencial de colisión antes de la absorción estructural individual. Por eso la presión finalmente aplicada puede no conservar una relación aritmética 10:90 si los dos receptores tienen Estabilidad o equipo diferentes. La regla de destino sí se conserva exactamente.

El bloqueo perfecto utiliza el mismo potencial de colisión que el bloqueo normal bajo las mismas condiciones de ataque. Su diferencia es la distribución. No recibe un multiplicador de daño adicional por ser perfecto.

## 7. Deuda de Impacto — memoria estructural

La Deuda de Impacto es un estado interno, no una barra ni un recurso que el jugador tenga que administrar.

Cada impacto recibido aumenta la deuda de forma no lineal:

\[
\boxed{
B_{nuevo}=1-(1-B_{actual})e^{-P_{recibida}/C_D}
}
\]

Donde \(C_D\) es la escala de carga estructural del perfil del combatiente, expresada en puntos de Postura. No es un límite de presión: determina cuánto tarda la estructura en quedar comprometida.

Durante un intervalo sin nuevo impacto, la deuda disminuye exponencialmente:

\[
\boxed{
B(t+\Delta t)=B(t)e^{-\Delta t/\tau_D}
}
\]

Donde \(\tau_D\) es el tiempo característico de descarga estructural, configurable por perfil.

Consecuencias:

- Los impactos consecutivos antes de descargar la deuda resultan progresivamente más difíciles de absorber.
- Una pausa permite recuperar capacidad estructural sin necesidad de introducir otra barra visible.
- Los golpes muy fuertes elevan la deuda más que los golpes ligeros.
- La deuda nunca sustituye a la presión de Postura: son magnitudes distintas. La presión se acumula en Postura; la deuda modifica temporalmente la capacidad de absorber los siguientes impactos.
- La deuda se actualiza únicamente para los objetivos que recibieron presión efectiva. El 90 % descartado de un bloqueo perfecto enemigo no genera deuda en el jugador.

## 8. Orden determinista de resolución

Para un ataque físico bloqueado:

1. Separar los componentes físicos y elementales del ataque.
2. Resolver el componente físico ofensivo hasta obtener \(D_F\), antes de la mitigación del bloqueo.
3. Leer Ruptura derivada del atacante y firma del movimiento.
4. Calcular \(P_C\).
5. Determinar si la respuesta fue bloqueo normal o perfecto y quién lo ejecutó.
6. Distribuir \(P_C\) conforme a las reglas 100/0, 10/90 o 10/0.
7. Para cada receptor no descartado, calcular \(S_{ef}\) con su Estabilidad derivada, equipo, guardia y deuda actuales.
8. Calcular \(\Psi\) y la presión postural efectiva recibida.
9. Aplicar la presión a Postura, respetando la capacidad máxima individual.
10. Actualizar la Deuda de Impacto de cada receptor que recibió presión.
11. Resolver el componente elemental directamente contra Vitalidad. Su presión postural se obtiene por la conversión proporcional de la sección 2, sin pasar por el bloqueo.
12. No ejecutar recuperación de Postura ni descarga de deuda antes de haber resuelto los impactos del mismo instante. El orden temporal debe ser determinista.

## 9. Simulación matemática normalizada

Estas pruebas comparan relaciones, no valores absolutos del juego. Se fija \(A_m=0\), \(B_t=0\), equipo y guardia neutrales. Los resultados se expresan como múltiplos de \(P_{ref}\).

| Escenario | \(D_F/D_{ref}\) | \(R_a/R_{ref}\) | \(S_{ef}/S_{ref}\) | Presión aplicada |
|---|---:|---:|---:|---:|
| Referencia | 1 | 1 | 1 | 1,000 \(P_{ref}\) |
| Mitad de daño | 0,5 | 1 | 1 | 0,585 \(P_{ref}\) |
| Doble de daño | 2 | 1 | 1 | 1,585 \(P_{ref}\) |
| Doble Ruptura | 1 | 2 | 1 | 1,487 \(P_{ref}\) |
| Doble Estabilidad | 1 | 1 | 2 | 0,564 \(P_{ref}\) |
| Mitad de Estabilidad | 1 | 1 | 0,5 | 1,436 \(P_{ref}\) |
| Doble Ruptura y doble Estabilidad | 1 | 2 | 2 | 0,838 \(P_{ref}\) |

Lectura:

- La relación Ruptura/Estabilidad puede cambiar el resultado sin que el daño base cambie.
- Una Estabilidad alta puede compensar una Ruptura alta.
- La relación no es lineal: duplicar una entrada no duplica automáticamente la presión.
- El daño físico sigue siendo relevante, pero sus aumentos marginales se moderan.
- La fórmula no usa un máximo por impacto. Los resultados altos siguen siendo posibles y se resuelven contra la Postura máxima del objetivo.

### Prueba de distribución perfecta

Con ambos receptores en el perfil estructural de referencia y un potencial de colisión \(P_C=P_{ref}\):

| Respuesta | Defensor | Atacante |
|---|---:|---:|
| Bloqueo normal | 1,000 \(P_{ref}\) | 0 |
| Perfecto del jugador | 0,100 \(P_{ref}\) | 0,900 \(P_{ref}\) |
| Perfecto del enemigo | 0,100 \(P_{ref}\) | 0 (90 % descartado) |

La tabla supone respuestas estructurales iguales a la referencia. Con estadísticas/equipo diferentes, cada fracción se modifica por la función de absorción de su receptor.

## 10. Parámetros y estado de calibración

| Parámetro | Valor inicial | Estado |
|---|---:|---|
| Exponente de Ruptura \(\alpha\) | 0,85 | Propuesta inicial para simulación |
| Exponente de respuesta estructural \(\nu\) | 1,35 | Propuesta inicial para simulación |
| Sensibilidad de deuda \(\lambda\) | 0,60 | Propuesta inicial para simulación |
| \(D_{ref}\) | Por perfil de encuentro | Requiere catálogo de ataques |
| \(P_{ref}\) | Por perfil de encuentro | Requiere calibración contra Postura |
| \(R_{ref}\), \(S_{ref}\) | Por banda de escala | Requiere distribución real de estadísticas derivadas |
| \(A_m\) | Por movimiento | Requiere clasificación de ataques |
| \(H_e\), \(H_g\) | Por equipo/guardia | Requiere perfiles de equipo y técnicas |
| \(C_D\), \(\tau_D\) | Por combatiente/arquetipo | Requiere simulación de secuencias |

Los tres parámetros numéricos iniciales definen la forma de las curvas, no el balance final. Los valores de referencia, perfiles de ataque, absorción de equipo y descarga de deuda deben calibrarse con el catálogo real y simulaciones de jugador, enemigos, élites, jefes y colosos.

## 11. Batería de validación obligatoria

Pruebas unitarias añadidas para las propiedades marcadas con ✓. La validación de producción requiere completar la batería restante:

1. ✓ Impacto de referencia, daño físico cero y crecimiento sublineal al aumentar Ruptura. La matriz completa de ataques débiles, medios, pesados y excepcionales sigue pendiente.
2. ✓ Estabilidad por debajo, en y por encima de referencia; barrido completo de extremos sigue pendiente.
3. Equipamiento ligero, arma de bloqueo, escudo y configuraciones defensivas mixtas (pendiente de perfiles de contenido).
4. ✓ Bloqueo normal, bloqueo perfecto del jugador y bloqueo perfecto enemigo.
5. ✓ Conversión directa 1:1 por daño efectivo y composición matemática de un impacto mixto; el pipeline de ataques físicos, elementales y mixtos está implementado en `CombatImpactResolutionCoordinator`, aunque requiere ampliar cobertura de casos límite.
6. ✓ Acumulación y descarga matemática de Deuda; ✓ coordinación temporal lógica y persistencia durable por archivo mediante `JsonCombatTemporalStateStore`. La composición del host y las secuencias extensas de simulación siguen pendientes.
7. ✓ Integración temporal con recursos de Postura reales; barridos de perfiles con Postura máxima pequeña y grande, incluidos jefes y colosos, pendientes.
8. Ataques cuyo daño físico potencial sea cero, para verificar que la presión por bloqueo también sea cero.
9. Casos extremos de Ruptura/Estabilidad para detectar explosiones numéricas, pérdida de precisión o resultados inválidos.
10. ✓ Verificación de que el 90 % descartado por un bloqueo perfecto enemigo nunca afecte al atacante ni genere Deuda.
11. Verificación de que el componente elemental nunca sea bloqueado ni incluido en el reparto 10/90.
12. Comparación entre presión recibida, número de impactos para romper Postura, tiempo de recuperación y duración del encuentro.

Registrar por impacto: daño físico potencial, firma del movimiento, Ruptura, Estabilidad efectiva de cada receptor, deuda previa/nueva, potencial de colisión, asignación, presión aplicada y Postura resultante.

## 12. Límites y decisiones no asumidas

- Este modelo no modifica la fórmula confirmada de presión por daño directo a Vitalidad.
- No convierte daño periódico en presión automáticamente.
- No añade una barra de resistencia ni una barra visible de Deuda.
- No introduce un límite por impacto.
- No concede a los enemigos inmunidad al bloqueo perfecto del jugador.
- No introduce multiplicadores de jefe ocultos: los jefes usan perfiles y estadísticas de su escala.
- No declara calibrado el balance final sin la batería de pruebas jugables.
- `ImpactResonanceCalculator` y `VitalityPostureConversionCalculator` están conectadas al flujo de impactos mediante `CombatImpactResolutionCoordinator`. La recuperación y descarga temporal ya están conectadas al reloj lógico mediante `CombatTemporalCoordinator`; el adaptador JSON durable existe. Falta componer el ciclo de combate del host para registrar combatientes, conectar los consumidores y ejecutar el pase temporal después de todos los impactos del instante.

## 13. Decisión de diseño recomendada

Adoptar el Modelo de Resonancia del Impacto como especificación matemática de referencia del sistema de Postura. El modelo ya está integrado en el coordinador central de impactos. Mantener \(\alpha=0.85\), \(\nu=1.35\) y \(\lambda=0.60\) como parámetros iniciales de simulación; ajustar \(D_{ref}\), \(P_{ref}\), referencias derivadas y dinámica de Deuda con la batería completa antes de fijar el balance de producción.
