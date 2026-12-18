using MythicalExodus.Application.Architecture;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Resources;

/// <summary>
/// Authoritative application boundary for runtime energy mutations.
/// Attribute-driven maximum changes remain part of the progression transaction.
/// </summary>
public sealed class PlayerEnergyStateService
{
    private readonly IPlayerEnergyStateRepository _repository;
    private readonly DataOwnershipGuard _ownershipGuard;
    private readonly IPlayerEnergyMutationAuthority? _mutationAuthority;

    public PlayerEnergyStateService(
        IPlayerEnergyStateRepository repository,
        DataOwnershipGuard? ownershipGuard = null,
        IPlayerEnergyMutationAuthority? mutationAuthority = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _ownershipGuard = ownershipGuard ?? CurrentDataOwnershipCatalog.CreateGuard();
        _mutationAuthority = mutationAuthority;
    }

    public Result<PlayerEnergyState> Spend(EntityId playerId, PlayerEnergyType energy, decimal amount) =>
        Apply(playerId, state => state.TrySpend(energy, amount));

    /// <summary>
    /// Applies a consumable's explicit restoration. Inventory ownership/consumption
    /// must be coordinated by the caller until an inventory domain exists.
    /// </summary>
    internal Result<PlayerEnergyState> RestoreFromConsumable(EntityId playerId, PlayerEnergyType energy, decimal amount) =>
        Apply(playerId, state => state.TryRestoreFromConsumable(energy, amount));

    public Result<PlayerEnergyState> RestoreAtRest(EntityId playerId)
    {
        var decision = _mutationAuthority?.EvaluateRestRestore(playerId);
        if (decision is null || !decision.IsAuthorized)
            return Failure("energy.rest.not_authorized",
                decision?.Reason ?? "The host has not provided an energy-rest authority.");
        return Apply(playerId, state => state.TryRestoreAtRest());
    }

    public Result<PlayerEnergyState> UnlockAfterSpecialization(
        EntityId playerId,
        PlayerEnergyType energy,
        decimal initialCurrent)
    {
        var decision = _mutationAuthority?.EvaluateSpecializationUnlock(playerId, energy);
        if (decision is null || !decision.IsAuthorized)
            return Failure("energy.unlock.authorization_required",
                decision?.Reason ?? "The host has not provided a specialization authority.");
        return Apply(playerId, state => state.TryUnlock(energy, initialCurrent));
    }

    /// <summary>
    /// Commits a domain-produced transition against its exact expected snapshot.
    /// Reconfiguration of maxima is deliberately excluded; progression owns that transaction.
    /// </summary>
    internal Result<PlayerEnergyState> CommitTransition(
        PlayerEnergyState expectedState,
        PlayerEnergyState updatedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);
        ArgumentNullException.ThrowIfNull(updatedState);
        EnsureOwnership();

        if (expectedState.PlayerId != updatedState.PlayerId)
            return Failure("energy.identity.mismatch", "An energy transition must preserve player identity.");
        if (updatedState == expectedState)
            return Result<PlayerEnergyState>.Success(expectedState);
        if (updatedState.Revision != checked(expectedState.Revision + 1))
            return Failure("energy.revision.invalid", "An energy transition must advance its revision exactly once.");

        if (!_repository.TryUpdateEnergyState(expectedState, updatedState))
            return Failure("energy.revision_conflict", "The player energy state changed before this transition could commit. Reload and retry.");

        return Result<PlayerEnergyState>.Success(updatedState);
    }

    private Result<PlayerEnergyState> Apply(
        EntityId playerId,
        Func<PlayerEnergyState, Result<PlayerEnergyState>> transition)
    {
        if (playerId.IsEmpty)
            return Failure("energy.player.invalid", "A valid player identifier is required.");
        EnsureOwnership();
        var current = _repository.LoadEnergyState(playerId);
        if (current is null)
            return Failure("energy.state.not_found", "No authoritative energy state exists for this player.");

        var result = transition(current);
        if (result.IsFailure)
            return Result<PlayerEnergyState>.Failure(result.Error!);
        return CommitTransition(current, result.Value);
    }

    private void EnsureOwnership() =>
        _ownershipGuard.EnsureOwner(
            new AuthoritativeDataKey("player.energy"),
            new DataOwnerId("PlayerEnergyState"));

    private static Result<PlayerEnergyState> Failure(string code, string message) =>
        Result<PlayerEnergyState>.Failure(new GameError(code, message));
}
