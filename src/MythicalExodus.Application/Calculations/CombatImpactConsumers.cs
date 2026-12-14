using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Calculations;

/// <summary>Port to the authoritative combatant state owner (simulation/world adapter).</summary>
public interface ICombatantCombatStateSink
{
    void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt);
}

/// <summary>
/// Real state consumer: commits the immutable resource/debt result to the owner
/// of the combatant state. The sink implementation belongs to the runtime adapter.
/// </summary>
public sealed class CombatantCombatStateConsumer
    : ICalculationConsumer<CombatantStateUpdatedConsumerContract>
{
    private readonly ICombatantCombatStateSink _sink;

    public CombatantCombatStateConsumer(ICombatantCombatStateSink sink) =>
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));

    public string ConsumerId => "combatant.authoritative-state";

    public void Consume(CombatantStateUpdatedConsumerContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (_sink is ICombatTemporalStateStore temporalStore)
        {
            temporalStore.RecordImpact(
                contract.EntityId,
                contract.Resources,
                contract.ImpactDebt,
                contract.Impact.PosturePressureApplied);
            return;
        }

        _sink.Update(contract.EntityId, contract.Resources, contract.ImpactDebt);
    }
}


/// <summary>Signals that an impact could not commit because one participant snapshot was stale.</summary>
public sealed class CombatImpactCommitConflictException : InvalidOperationException
{
    public CombatImpactCommitConflictException(Guid impactId)
        : base($"Combat impact '{impactId}' could not be committed because a participant revision changed.")
    {
        ImpactId = impactId;
    }

    public Guid ImpactId { get; }
}

/// <summary>
/// Commits all participant state changes for one impact through the temporal store's
/// single atomic operation. It never applies participants individually.
/// </summary>
public sealed class CombatantImpactStateBatchConsumer
    : ICalculationConsumer<CombatantImpactStateBatchConsumerContract>
{
    private readonly ICombatTemporalStateStore _store;
    private readonly CombatImpactOutboxDispatcher _outboxDispatcher;

    public CombatantImpactStateBatchConsumer(
        ICombatTemporalStateStore store,
        IMuertebenditaEligibilitySink eligibilitySink,
        ICombatImpactEventSink eventSink)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _outboxDispatcher = new CombatImpactOutboxDispatcher(store, eligibilitySink, eventSink);
    }

    public string ConsumerId => "combatant.authoritative-impact-batch";

    public void Consume(CombatantImpactStateBatchConsumerContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        var committed = string.IsNullOrWhiteSpace(contract.RequestFingerprint)
            ? _store.CommitImpactBatch(contract.ImpactId, contract.Mutations, contract.Resolution)
            : _store.CommitImpactBatch(contract.ImpactId, contract.Mutations, contract.Resolution, contract.RequestFingerprint);
        if (!committed)
            throw new CombatImpactCommitConflictException(contract.ImpactId);
        _outboxDispatcher.DispatchPending();
    }
}

/// <summary>Port to the interaction/action system that exposes Muertebendita eligibility.</summary>
public interface IMuertebenditaEligibilitySink
{
    void SetEligible(EntityId entityId, bool isEligible);
}

/// <summary>
/// Eligibility consumer: updates whether an execution opportunity is available.
/// It never performs the execution automatically; the player/action system must
/// still request and validate Muertebendita.
/// </summary>
public sealed class MuertebenditaEligibilityConsumer
    : ICalculationConsumer<CombatantStateUpdatedConsumerContract>
{
    private readonly IMuertebenditaEligibilitySink _sink;

    public MuertebenditaEligibilityConsumer(IMuertebenditaEligibilitySink sink) =>
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));

    public string ConsumerId => "combatant.muertebendita-eligibility";

    public void Consume(CombatantStateUpdatedConsumerContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        _sink.SetEligible(contract.EntityId, contract.MuertebenditaEligible);
    }
}

/// <summary>Port to the domain-event or combat-event publication mechanism.</summary>
public interface ICombatImpactEventSink
{
    /// <summary>Must be idempotent: repeated delivery of the same ImpactId cannot duplicate effects.</summary>
    void Publish(Guid impactId, CombatImpactResolutionResult impact);
}

/// <summary>
/// Optional acknowledgement port for sinks that keep only in-flight delivery
/// deduplication state. Called only after the durable outbox entry is acknowledged.
/// </summary>
public interface ICombatImpactEventAcknowledgementSink
{
    void Acknowledge(Guid impactId);
}

/// <summary>
/// Event consumer: forwards the completed, auditable impact to downstream
/// systems without allowing those systems to recalculate or reapply damage.
/// </summary>
public sealed class CombatImpactEventConsumer
    : ICalculationConsumer<CombatImpactResolvedConsumerContract>
{
    private readonly ICombatImpactEventSink _sink;

    public CombatImpactEventConsumer(ICombatImpactEventSink sink) =>
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));

    public string ConsumerId => "combat.impact-event";

    public void Consume(CombatImpactResolvedConsumerContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        _sink.Publish(contract.ImpactId, contract.Resolution);
    }
}

/// <summary>
/// Explicit composition helper for the real consumers of resolved combat impacts.
/// The runtime supplies the three sinks; no global service locator is used.
/// </summary>
public static class CombatImpactConsumerRegistration
{
    public static void Register(
        CalculationCoordinator coordinator,
        ICombatantCombatStateSink stateSink,
        IMuertebenditaEligibilitySink eligibilitySink,
        ICombatImpactEventSink eventSink)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        ArgumentNullException.ThrowIfNull(stateSink);
        ArgumentNullException.ThrowIfNull(eligibilitySink);
        ArgumentNullException.ThrowIfNull(eventSink);

        if (stateSink is ICombatTemporalStateStore temporalStore)
        {
            coordinator.RegisterConsumer(
                CombatImpactResolutionCoordinator.CombatantStateBatchProducerId,
                new CombatantImpactStateBatchConsumer(temporalStore, eligibilitySink, eventSink));
        }
        else
        {
            coordinator.RegisterConsumer(
                CombatImpactResolutionCoordinator.CombatantStateProducerId,
                new CombatantCombatStateConsumer(stateSink));
            coordinator.RegisterConsumer(
                CombatImpactResolutionCoordinator.CombatantStateProducerId,
                new MuertebenditaEligibilityConsumer(eligibilitySink));
            coordinator.RegisterConsumer(
                CombatImpactResolutionCoordinator.ResolvedImpactProducerId,
                new CombatImpactEventConsumer(eventSink));
        }
    }
}
