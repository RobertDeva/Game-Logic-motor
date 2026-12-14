using MythicalExodus.Application.Combat;

namespace MythicalExodus.Application.Calculations;

/// <summary>
/// Delivers durable impact notifications after their state transaction has committed.
/// Eligibility updates are repeatable assignments; event sinks must deduplicate by ImpactId.
/// An entry is acknowledged only after every delivery succeeds.
/// </summary>
public sealed class CombatImpactOutboxDispatcher
{
    private readonly ICombatTemporalStateStore _store;
    private readonly IMuertebenditaEligibilitySink _eligibilitySink;
    private readonly ICombatImpactEventSink _eventSink;

    public CombatImpactOutboxDispatcher(
        ICombatTemporalStateStore store,
        IMuertebenditaEligibilitySink eligibilitySink,
        ICombatImpactEventSink eventSink)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _eligibilitySink = eligibilitySink ?? throw new ArgumentNullException(nameof(eligibilitySink));
        _eventSink = eventSink ?? throw new ArgumentNullException(nameof(eventSink));
    }

    public int DispatchPending()
    {
        var delivered = 0;
        foreach (var entry in _store.GetPendingImpactOutbox())
        {
            foreach (var update in entry.EligibilityUpdates)
                _eligibilitySink.SetEligible(update.EntityId, update.IsEligible);

            _eventSink.Publish(entry.ImpactId, entry.Resolution);
            if (!_store.MarkImpactOutboxDelivered(entry.ImpactId))
                throw new InvalidOperationException(
                    $"Impact outbox entry '{entry.ImpactId}' disappeared before acknowledgement.");

            if (_eventSink is ICombatImpactEventAcknowledgementSink acknowledgementSink)
                acknowledgementSink.Acknowledge(entry.ImpactId);

            delivered++;
        }

        return delivered;
    }
}
