namespace MythicalExodus.Domain.Calculations;

/// <summary>
/// Common typed entry point for an independent calculation subsystem.
/// Implementations must be deterministic for the same input and configuration.
/// </summary>
public interface ICalculationModule<in TInput, out TResult>
{
    TResult Calculate(TInput input);
}

/// <summary>Marker and version boundary for data delivered to downstream consumers.</summary>
public interface ICalculationConsumerContract
{
    string ContractVersion { get; }
}

/// <summary>Creates a consumer-facing contract from one completed calculation result.</summary>
public interface ICalculationContractFactory<in TResult, out TContract>
    where TContract : ICalculationConsumerContract
{
    TContract Create(TResult result);
}

/// <summary>
/// A downstream system that consumes one specific contract. Consumers do not know
/// which calculator produced the data or how that calculator is implemented.
/// </summary>
public interface ICalculationConsumer<in TContract>
    where TContract : ICalculationConsumerContract
{
    string ConsumerId { get; }
    void Consume(TContract contract);
}
