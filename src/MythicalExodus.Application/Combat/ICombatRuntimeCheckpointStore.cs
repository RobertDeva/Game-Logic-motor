using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Durable host-owned snapshot for scheduler, spatial and contact runtime state.</summary>
public interface ICombatRuntimeCheckpointStore
{
    string? LoadRuntimeCheckpoint();

    void SaveRuntimeCheckpoint(string json);

    /// <summary>Atomically persists the completed runtime snapshot and its logical clock checkpoint.</summary>
    void SaveRuntimeCheckpoint(string json, SimulationInstant completedInstant);
}
