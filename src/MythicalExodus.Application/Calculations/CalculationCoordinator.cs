using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Application.Calculations;

/// <summary>
/// Coordinates calculation execution and routes resulting typed contracts to
/// explicitly registered consumers. It owns no game formulas or domain state.
/// Register consumers during composition, then publish on the authoritative
/// simulation thread in a deterministic order.
/// </summary>
public sealed class CalculationCoordinator
{
    private readonly Dictionary<ConsumerRoute, List<IConsumerInvoker>> _routes = new();
    private readonly List<CalculationConsumerRelationship> _relationships = [];

    public void RegisterConsumer<TContract>(
        string producerId,
        ICalculationConsumer<TContract> consumer)
        where TContract : ICalculationConsumerContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(producerId);
        ArgumentNullException.ThrowIfNull(consumer);
        ArgumentException.ThrowIfNullOrWhiteSpace(consumer.ConsumerId);

        var normalizedProducerId = producerId.Trim();
        var normalizedConsumerId = consumer.ConsumerId.Trim();
        var route = new ConsumerRoute(normalizedProducerId, typeof(TContract));

        if (!_routes.TryGetValue(route, out var consumers))
        {
            consumers = [];
            _routes.Add(route, consumers);
        }

        if (consumers.Any(item => string.Equals(item.ConsumerId, normalizedConsumerId, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"Consumer '{normalizedConsumerId}' is already registered for producer '{normalizedProducerId}' and contract '{typeof(TContract).Name}'.");
        }

        consumers.Add(new ConsumerInvoker<TContract>(normalizedConsumerId, consumer));
        _relationships.Add(new CalculationConsumerRelationship(
            normalizedProducerId,
            normalizedConsumerId,
            typeof(TContract).FullName ?? typeof(TContract).Name));
    }

    /// <summary>
    /// Runs one module, creates its consumer contract, and publishes it only when
    /// the required predicate explicitly accepts the calculation result.
    /// </summary>
    public TResult Execute<TInput, TResult, TContract>(
        string producerId,
        ICalculationModule<TInput, TResult> module,
        TInput input,
        ICalculationContractFactory<TResult, TContract> contractFactory,
        Func<TResult, bool> shouldPublish)
        where TContract : ICalculationConsumerContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(producerId);
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(contractFactory);
        ArgumentNullException.ThrowIfNull(shouldPublish);

        var result = module.Calculate(input);
        if (shouldPublish(result))
        {
            var contract = contractFactory.Create(result);
            Publish(producerId, contract);
        }

        return result;
    }

    /// <summary>
    /// Publishes a completed contract to consumers registered for this producer
    /// and this exact contract type. Delivery follows registration order.
    /// </summary>
    public CalculationDispatchReport Publish<TContract>(string producerId, TContract contract)
        where TContract : ICalculationConsumerContract
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(producerId);
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentException.ThrowIfNullOrWhiteSpace(contract.ContractVersion);

        var normalizedProducerId = producerId.Trim();
        var route = new ConsumerRoute(normalizedProducerId, typeof(TContract));
        if (!_routes.TryGetValue(route, out var consumers))
        {
            return new CalculationDispatchReport(
                normalizedProducerId,
                typeof(TContract).FullName ?? typeof(TContract).Name,
                contract.ContractVersion,
                0);
        }

        foreach (var consumer in consumers)
            consumer.Consume(contract);

        return new CalculationDispatchReport(
            normalizedProducerId,
            typeof(TContract).FullName ?? typeof(TContract).Name,
            contract.ContractVersion,
            consumers.Count);
    }

    /// <summary>Returns a stable snapshot of the explicitly configured producer-consumer graph.</summary>
    public IReadOnlyList<CalculationConsumerRelationship> GetRelationships() =>
        Array.AsReadOnly(_relationships.ToArray());

    private readonly record struct ConsumerRoute(string ProducerId, Type ContractType);

    private interface IConsumerInvoker
    {
        string ConsumerId { get; }
        void Consume(object contract);
    }

    private sealed class ConsumerInvoker<TContract>(
        string consumerId,
        ICalculationConsumer<TContract> consumer) : IConsumerInvoker
        where TContract : ICalculationConsumerContract
    {
        public string ConsumerId { get; } = consumerId;

        public void Consume(object contract) => consumer.Consume((TContract)contract);
    }
}

public sealed record CalculationConsumerRelationship(
    string ProducerId,
    string ConsumerId,
    string ContractType);

public sealed record CalculationDispatchReport(
    string ProducerId,
    string ContractType,
    string ContractVersion,
    int ConsumersNotified);
