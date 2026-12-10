# Integración del paso temporal de combate — Mythical Exodus

**Estado:** \`CombatSimulationStepCoordinator\` y \`CombatTemporalCoordinator\` están implementados y probados. \`JsonCombatTemporalStateStore\` proporciona persistencia durable por archivo. La composición en un host de combate ejecutable y la atomicidad global entre combatientes siguen pendientes.

## 1. Propósito

La recuperación de Postura y la descarga de Deuda de Impacto deben ejecutarse después de resolver todos los impactos que pertenecen al mismo instante lógico. No se debe recuperar Postura entre dos impactos del mismo paso.

\`CombatSimulationStepCoordinator\` ofrece el punto de ordenación para el host:

1. El host avanza su reloj lógico.
2. El host prepara el lote completo de impactos correspondiente al instante actual.
3. \`ProcessCurrentInstant\` ejecuta el callback que resuelve y publica ese lote.
4. Solo si el lote termina correctamente, el coordinador ejecuta \`CombatTemporalCoordinator.ProcessElapsedTime()\`.
5. El resultado informa tanto el lote de impactos como los combatientes procesados, sin cambios o en conflicto de revisión.

El coordinador no avanza el reloj, no crea solicitudes de ataque y no define el orden interno del lote. Esas responsabilidades pertenecen al host y al sistema de acciones.

## 2. Composición requerida

El host debe crear una sola instancia autoritativa de \`ICombatTemporalStateStore\` para la sesión/partida. Para persistencia JSON:

- Crear \`JsonCombatTemporalStateStore\` con la ruta del archivo de guardado de esa partida.
- Registrar en el store cada combatiente que deba participar en la simulación temporal.
- Pasar esa misma instancia como \`stateSink\` a \`CombatImpactConsumerRegistration.Register\`.
- Crear \`CombatTemporalCoordinator\` con el mismo \`IGameClock\`, el store y la frecuencia de ticks del host.
- Crear \`CombatSimulationStepCoordinator\` con ese coordinador temporal.
- Resolver los impactos a través de \`CombatImpactResolutionCoordinator\`, que publica los contratos de estado a los consumidores registrados.

No deben existir dos stores distintos para el coordinador temporal y los consumidores de impactos: eso separaría los recursos/deuda del indicador de presión y rompería la coherencia temporal.

## 3. Contrato de llamada

Ejemplo esquemático del punto de integración:

\`\`\`csharp
var stepResult = combatStepCoordinator.ProcessCurrentInstant(() =>
{
    var resolvedImpacts = new List<CombatImpactResolutionResult>();

    foreach (var request in orderedRequestsForCurrentInstant)
    {
        var impact = impactResolutionCoordinator.Resolve(request);
        if (impact.IsFailure)
        {
            return Result<IReadOnlyList<CombatImpactResolutionResult>>
                .Failure(impact.Error!);
        }

        resolvedImpacts.Add(impact.Value);
    }

    return Result<IReadOnlyList<CombatImpactResolutionResult>>
        .Success(resolvedImpacts);
});
\`\`\`

\`orderedRequestsForCurrentInstant\` representa el lote completo que el host ha decidido resolver en ese instante. La secuencia debe ser determinista.

El host debe llamar \`ProcessCurrentInstant\` una sola vez por avance lógico. No debe llamar además a \`CombatTemporalCoordinator.ProcessElapsedTime()\` al final del mismo paso: eso duplicaría la responsabilidad de coordinación.

## 4. Fallos y reintentos

- Si el callback del lote devuelve un resultado fallido, el pase temporal no se ejecuta.
- Si el pase temporal informa conflictos de revisión, el host puede llamar \`RetryTemporalPhase()\`. Este método vuelve a intentar únicamente la recuperación/descarga temporal y no vuelve a ejecutar el lote de impactos.
- Si el cálculo temporal falla, los impactos ya publicados no se revierten automáticamente. El intervalo temporal no se considera procesado para los combatientes que no hayan podido confirmar su commit.
- El coordinador no deduplica llamadas repetidas a \`ProcessCurrentInstant\`; el host debe garantizar una llamada por instante.

## 5. Garantías y límites actuales

Garantías disponibles:

- Tiempo lógico explícito; no se consulta el reloj de pared.
- La recuperación y descarga ocurren después del lote de impactos exitoso.
- El estado temporal de cada combatiente se confirma con revisión.
- El adaptador JSON persiste recursos, estadísticas, deuda, instante, presión pendiente y revisión.
- Los conflictos temporales pueden reintentarse sin volver a publicar impactos.

Límites que siguen abiertos:

1. El host headless actual todavía no contiene un bucle de combate ejecutable ni la composición de los adaptadores de elegibilidad/eventos.
2. El contrato actual no proporciona una operación de desregistro/traslado de combatientes entre encuentros; el ciclo de vida de los estados temporales debe resolverse al construir el host.
3. La entrega síncrona de consumidores no constituye una transacción global. Si un lote afecta atacante y defensor y falla entre ambas publicaciones, todavía no existe rollback, outbox ni idempotencia integral. Esa es la siguiente fase independiente.
4. La validación debe ampliarse a perfiles de jugador, enemigos normales, élites, jefes y colosos, incluidos múltiples impactos en un mismo instante y reinicio/carga.

## 6. Criterio de cierre

La integración temporal del combate estará cerrada cuando el host real:

- componga un único store temporal durable;
- registre y gestione correctamente el ciclo de vida de todos los combatientes activos;
- publique cada impacto en el mismo store;
- ejecute \`ProcessCurrentInstant\` una vez por paso lógico, después de resolver el lote completo;
- demuestre mediante pruebas de integración que recuperación normal, recuperación bajo presión y descarga de Deuda funcionan para jugador, enemigos, élites, jefes y colosos;
- pueda guardar y restaurar el estado sin perder intervalos ni indicadores de presión.
