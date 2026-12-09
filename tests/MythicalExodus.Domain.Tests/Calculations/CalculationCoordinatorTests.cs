using MythicalExodus.Application.Calculations;
using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Domain.Tests.Calculations;

public sealed class CalculationCoordinatorTests
{
    [Fact]
    public void Execute_builds_one_contract_and_notifies_all_registered_consumers()
    {
        var coordinator = new CalculationCoordinator();
        var first = new NumberConsumer("first");
        var second = new NumberConsumer("second");
        coordinator.RegisterConsumer("numbers", first);
        coordinator.RegisterConsumer("numbers", second);

        var result = coordinator.Execute(
            "numbers",
            new DoubleModule(),
            21,
            new NumberContractFactory(),
            shouldPublish: _ => true);

        Assert.Equal(42, result);
        Assert.Equal(42, first.LastValue);
        Assert.Equal(42, second.LastValue);
        Assert.Equal(2, coordinator.GetRelationships().Count);
    }

    [Fact]
    public void Execute_does_not_publish_when_result_is_rejected()
    {
        var coordinator = new CalculationCoordinator();
        var consumer = new NumberConsumer("number-consumer");
        coordinator.RegisterConsumer("numbers", consumer);

        var result = coordinator.Execute(
            "numbers",
            new DoubleModule(),
            21,
            new NumberContractFactory(),
            shouldPublish: value => value < 0);

        Assert.Equal(42, result);
        Assert.Null(consumer.LastValue);
    }

    [Fact]
    public void Execute_requires_an_explicit_publication_policy()
    {
        var coordinator = new CalculationCoordinator();

        Assert.Throws<ArgumentNullException>(() => coordinator.Execute(
            "numbers",
            new DoubleModule(),
            21,
            new NumberContractFactory(),
            shouldPublish: null!));
    }

    [Fact]
    public void Registration_rejects_duplicate_consumer_ids_for_the_same_route()
    {
        var coordinator = new CalculationCoordinator();
        coordinator.RegisterConsumer("numbers", new NumberConsumer("same"));

        Assert.Throws<InvalidOperationException>(() =>
            coordinator.RegisterConsumer("numbers", new NumberConsumer("same")));
    }

    [Fact]
    public void Publishing_without_registered_consumers_returns_zero_deliveries()
    {
        var coordinator = new CalculationCoordinator();

        var report = coordinator.Publish("numbers", new NumberContract(10));

        Assert.Equal(0, report.ConsumersNotified);
        Assert.Equal(NumberContract.Version, report.ContractVersion);
    }

    private sealed class DoubleModule : ICalculationModule<int, int>
    {
        public int Calculate(int input) => input * 2;
    }

    private sealed record NumberContract(int Value) : ICalculationConsumerContract
    {
        public const string Version = "NumberContract.V1";
        public string ContractVersion => Version;
    }

    private sealed class NumberContractFactory : ICalculationContractFactory<int, NumberContract>
    {
        public NumberContract Create(int result) => new(result);
    }

    private sealed class NumberConsumer(string consumerId) : ICalculationConsumer<NumberContract>
    {
        public string ConsumerId { get; } = consumerId;
        public int? LastValue { get; private set; }

        public void Consume(NumberContract contract) => LastValue = contract.Value;
    }
}
