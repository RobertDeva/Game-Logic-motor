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
/// Coordinates subsystem admission decisions with the shared action runtime. It
/// contains no combat, movement, traversal, interaction, AI or presentation rules.
/// </summary>
public sealed class ActionExecutionCoordinator
{
    private readonly ActionExecutionRuntime _runtime;

    public ActionExecutionCoordinator(ActionExecutionRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    }

    public long CurrentTick => _runtime.CurrentTick;

    /// <summary>Evaluates a subsystem policy and starts only requests it admits.</summary>
    public ActionExecutionCoordinationResult Submit(
        ActionExecutionRequest request,
        IActionAdmissionPolicy admissionPolicy)
    {
        ValidateRequest(request);
        ArgumentNullException.ThrowIfNull(admissionPolicy);

        var decision = admissionPolicy.Evaluate(request)
            ?? throw new InvalidOperationException("An admission policy must return a decision.");
        if (!Enum.IsDefined(decision.Disposition))
            throw new InvalidOperationException("An admission policy returned an unknown disposition.");

        if (decision.Disposition != ActionAdmissionDisposition.Admit)
            return new ActionExecutionCoordinationResult(
                decision.Disposition, null, _runtime.CurrentTick, decision.Reason);

        var instanceId = _runtime.Start(request.ActorId, request.Definition);
        return new ActionExecutionCoordinationResult(
            ActionAdmissionDisposition.Admit, instanceId, _runtime.CurrentTick, decision.Reason);
    }

    /// <summary>
    /// Starts an action already admitted by a subsystem-specific policy, consuming
    /// the stable identity that policy reserved. This is the adapter path for
    /// systems such as combat whose admission transition also updates subsystem state.
    /// </summary>
    public void StartAdmitted(ActionExecutionRequest request, long reservedInstanceId)
    {
        ValidateRequest(request);
        if (reservedInstanceId <= 0)
            throw new ArgumentOutOfRangeException(nameof(reservedInstanceId));
        _runtime.StartWithInstanceId(request.ActorId, reservedInstanceId, request.Definition);
    }

    private static void ValidateRequest(ActionExecutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Definition);
        if (request.ActorId.Value == Guid.Empty)
            throw new ArgumentException("A valid actor identifier is required.", nameof(request));
    }
}
