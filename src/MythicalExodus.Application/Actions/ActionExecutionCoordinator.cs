using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Actions;

/// <summary>A subsystem-neutral request to execute one authored logical action.</summary>
public sealed record ActionExecutionRequest(
    EntityId ActorId,
    ActionTimelineDefinition Definition);

/// <summary>Outcome selected by the consuming subsystem's admission policy.</summary>
public enum ActionAdmissionDisposition
{
    Admit = 0,
    Defer = 1,
    Reject = 2
}

/// <summary>
/// An admission decision. Deferred requests are not retained by the coordinator;
/// the policy that made the decision owns any pending-intent state.
/// </summary>
public sealed record ActionAdmissionDecision(
    ActionAdmissionDisposition Disposition,
    string? Reason = null)
{
    public static ActionAdmissionDecision Admit() =>
        new(ActionAdmissionDisposition.Admit);

    public static ActionAdmissionDecision Defer(string? reason = null) =>
        new(ActionAdmissionDisposition.Defer, reason);

    public static ActionAdmissionDecision Reject(string? reason = null) =>
        new(ActionAdmissionDisposition.Reject, reason);
}

/// <summary>
/// Subsystem-owned admission policy. Implementations decide whether a request may
/// start now; they must not rely on the shared runtime to queue deferred requests.
/// </summary>
public interface IActionAdmissionPolicy
{
    ActionAdmissionDecision Evaluate(ActionExecutionRequest request);
}

/// <summary>Result of submitting a request through the generic coordinator.</summary>
public sealed record ActionExecutionCoordinationResult(
    ActionAdmissionDisposition Disposition,
    long? InstanceId,
    long Tick,
    string? Reason);

/// <summary>
/// Coordinates admission decisions with the shared action runtime. It contains no
/// combat, movement, traversal, interaction, AI or presentation rules.
/// </summary>
public sealed class ActionExecutionCoordinator
{
    private readonly ActionExecutionRuntime _runtime;
    private readonly IActionAdmissionPolicy _admissionPolicy;

    public ActionExecutionCoordinator(
        ActionExecutionRuntime runtime,
        IActionAdmissionPolicy admissionPolicy)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _admissionPolicy = admissionPolicy ?? throw new ArgumentNullException(nameof(admissionPolicy));
    }

    public long CurrentTick => _runtime.CurrentTick;

    public ActionExecutionCoordinationResult Submit(ActionExecutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Definition);
        if (request.ActorId.Value == Guid.Empty)
            throw new ArgumentException("A valid actor identifier is required.", nameof(request));

        var decision = _admissionPolicy.Evaluate(request)
            ?? throw new InvalidOperationException("An admission policy must return a decision.");
        if (!Enum.IsDefined(decision.Disposition))
            throw new InvalidOperationException("An admission policy returned an unknown disposition.");

        if (decision.Disposition != ActionAdmissionDisposition.Admit)
            return new ActionExecutionCoordinationResult(
                decision.Disposition, null, _runtime.CurrentTick, decision.Reason);

        // Runtime.Start is itself atomic: it commits the ID, execution and
        // start-tick markers together, or leaves the runtime unchanged.
        var instanceId = _runtime.Start(request.ActorId, request.Definition);
        return new ActionExecutionCoordinationResult(
            ActionAdmissionDisposition.Admit, instanceId, _runtime.CurrentTick, decision.Reason);
    }
}
