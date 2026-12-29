using MythicalExodus.Application.Actions;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Actions;

public sealed class ActionExecutionCoordinatorTests
{
    [Fact]
    public void Admitted_request_starts_on_shared_runtime_and_returns_its_instance_identity()
    {
        var runtime = new ActionExecutionRuntime(initialTick: 12);
        var actor = EntityId.New();
        var definition = Timeline("generic.test.admitted");
        var coordinator = new ActionExecutionCoordinator(runtime);

        var result = coordinator.Submit(new ActionExecutionRequest(actor, definition), new FixedAdmissionPolicy(
            ActionAdmissionDecision.Admit()));

        Assert.Equal(ActionAdmissionDisposition.Admit, result.Disposition);
        Assert.Equal(1, result.InstanceId);
        Assert.Equal(12, result.Tick);
        var active = Assert.Single(runtime.GetActive(actor));
        Assert.Equal(result.InstanceId, active.InstanceId);
        Assert.Equal(definition.ActionId, active.Execution.Definition.ActionId);
        Assert.Equal(2, runtime.CaptureState().NextInstanceId);
    }

    [Theory]
    [InlineData(ActionAdmissionDisposition.Defer)]
    [InlineData(ActionAdmissionDisposition.Reject)]
    public void Deferred_or_rejected_request_does_not_mutate_runtime(ActionAdmissionDisposition disposition)
    {
        var runtime = new ActionExecutionRuntime(initialTick: 7);
        var actor = EntityId.New();
        var before = runtime.CaptureState();
        var coordinator = new ActionExecutionCoordinator(runtime);

        var result = coordinator.Submit(new ActionExecutionRequest(actor, Timeline("generic.test.not-admitted")), new FixedAdmissionPolicy(
            new ActionAdmissionDecision(disposition, "Policy decision.")));

        Assert.Equal(disposition, result.Disposition);
        Assert.Null(result.InstanceId);
        Assert.Equal(7, result.Tick);
        Assert.Equal("Policy decision.", result.Reason);
        var after = runtime.CaptureState();
        Assert.Equal(before.CurrentTick, after.CurrentTick);
        Assert.Equal(before.NextInstanceId, after.NextInstanceId);
        Assert.Equal(before.NextEventSequence, after.NextEventSequence);
        Assert.Empty(after.ActiveExecutions);
        Assert.Empty(after.PendingEvents!);
        Assert.Empty(after.ReservedInstanceIds!);
        Assert.Empty(runtime.GetActive(actor));
    }

    [Fact]
    public void Different_subsystem_policies_can_use_the_same_coordinator_contract()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        var policy = new MutableAdmissionPolicy();
        var coordinator = new ActionExecutionCoordinator(runtime);
        var request = new ActionExecutionRequest(actor, Timeline("generic.test.policy-change"));

        policy.Decision = ActionAdmissionDecision.Defer("Wait for traversal to finish.");
        var deferred = coordinator.Submit(request, policy);
        Assert.Equal(ActionAdmissionDisposition.Defer, deferred.Disposition);
        Assert.Empty(runtime.GetActive(actor));

        policy.Decision = ActionAdmissionDecision.Admit();
        var admitted = coordinator.Submit(request, policy);
        Assert.Equal(ActionAdmissionDisposition.Admit, admitted.Disposition);
        Assert.Single(runtime.GetActive(actor));
    }

    [Fact]
    public void Subsystem_admitted_action_consumes_its_reserved_identity_through_coordinator()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        var reservedId = runtime.ReserveInstanceId();
        var coordinator = new ActionExecutionCoordinator(runtime);

        coordinator.StartAdmitted(
            new ActionExecutionRequest(actor, Timeline("generic.test.reserved-start")),
            reservedId);

        var active = Assert.Single(runtime.GetActive(actor));
        Assert.Equal(reservedId, active.InstanceId);
        Assert.Empty(runtime.CaptureState().ReservedInstanceIds!);
    }

    [Fact]
    public void Invalid_actor_is_rejected_before_policy_or_runtime_mutation()
    {
        var runtime = new ActionExecutionRuntime();
        var policy = new CountingAdmissionPolicy();
        var coordinator = new ActionExecutionCoordinator(runtime);

        Assert.Throws<ArgumentException>(() => coordinator.Submit(
            new ActionExecutionRequest(default, Timeline("generic.test.invalid-actor")), policy));
        Assert.Equal(0, policy.CallCount);
        Assert.Equal(1, runtime.CaptureState().NextInstanceId);
    }

    private static ActionTimelineDefinition Timeline(string id) =>
        new(new ActionId(id), durationTicks: 5, recoveryTicks: 1, activePhaseStartsAtTick: 1);

    private sealed class FixedAdmissionPolicy(ActionAdmissionDecision decision) : IActionAdmissionPolicy
    {
        public ActionAdmissionDecision Evaluate(ActionExecutionRequest request) => decision;
    }

    private sealed class MutableAdmissionPolicy : IActionAdmissionPolicy
    {
        public ActionAdmissionDecision Decision { get; set; } = ActionAdmissionDecision.Reject();
        public ActionAdmissionDecision Evaluate(ActionExecutionRequest request) => Decision;
    }

    private sealed class CountingAdmissionPolicy : IActionAdmissionPolicy
    {
        public int CallCount { get; private set; }
        public ActionAdmissionDecision Evaluate(ActionExecutionRequest request)
        {
            CallCount++;
            return ActionAdmissionDecision.Admit();
        }
    }
}
