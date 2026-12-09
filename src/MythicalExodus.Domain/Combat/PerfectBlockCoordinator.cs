using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Coordinates the single authoritative perfect-block flow. Attack eligibility and
/// timing are validated here; ImpactResonanceCalculator owns the pressure mathematics.
/// </summary>
public sealed record PerfectBlockInput(
    bool AttackAllowsPerfectBlock,
    bool WasWithinPerfectWindow,
    CombatantResourceState DefenderResources,
    CombatantResourceState? AttackerResources,
    ImpactResonanceInput ResonanceInput);

/// <summary>
/// Immutable resource transition and resonance details produced by a perfect block.
/// Impact-debt values are returned for the owning application/state system to persist.
/// </summary>
public sealed record PerfectBlockResult(
    CombatantResourceState DefenderResources,
    CombatantResourceState? AttackerResources,
    ImpactResonanceResult Resonance);

/// <summary>
/// The only domain entry point for resolving a perfect block. It applies each
/// recipient's effective posture pressure once and never invents Vitality damage.
/// </summary>
public sealed class PerfectBlockCoordinator
{
    private readonly ImpactResonanceCalculator _resonanceCalculator;
    private readonly CombatResourceImpactApplier _impactApplier;

    public PerfectBlockCoordinator(ImpactResonanceCalculator resonanceCalculator)
    {
        _resonanceCalculator = resonanceCalculator ??
            throw new ArgumentNullException(nameof(resonanceCalculator));
        _impactApplier = new CombatResourceImpactApplier();
    }

    public Result<PerfectBlockResult> Resolve(PerfectBlockInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.DefenderResources);
        ArgumentNullException.ThrowIfNull(input.ResonanceInput);

        if (!input.AttackAllowsPerfectBlock)
        {
            return Result<PerfectBlockResult>.Failure(new GameError(
                "combat.perfect_block.incompatible_attack",
                "The attack does not allow a perfect block."));
        }

        if (!input.WasWithinPerfectWindow)
        {
            return Result<PerfectBlockResult>.Failure(new GameError(
                "combat.perfect_block.outside_window",
                "The response did not occur inside the perfect-block window."));
        }

        if (input.ResonanceInput.GuardKind == ImpactGuardKind.NormalBlock)
        {
            return Result<PerfectBlockResult>.Failure(new GameError(
                "combat.perfect_block.invalid_guard_kind",
                "A normal block cannot be resolved as a perfect block."));
        }

        if (input.ResonanceInput.GuardKind == ImpactGuardKind.PlayerPerfectBlock &&
            input.AttackerResources is null)
        {
            return Result<PerfectBlockResult>.Failure(new GameError(
                "combat.perfect_block.attacker_state_required",
                "A player perfect block requires the attacking enemy resource state."));
        }

        var resonance = _resonanceCalculator.Calculate(input.ResonanceInput);

        var defenderUpdate = _impactApplier.Apply(
            input.DefenderResources,
            new CombatResourceImpact(0m, resonance.DefenderReceivedPressure));
        if (defenderUpdate.IsFailure)
            return Result<PerfectBlockResult>.Failure(defenderUpdate.Error!);

        CombatantResourceState? attackerState = input.AttackerResources;
        if (resonance.AttackerReceivedPressure > 0m)
        {
            if (attackerState is null)
            {
                return Result<PerfectBlockResult>.Failure(new GameError(
                    "combat.perfect_block.attacker_state_required",
                    "The redirected impact requires the attacker's resource state."));
            }

            var attackerUpdate = _impactApplier.Apply(
                attackerState,
                new CombatResourceImpact(0m, resonance.AttackerReceivedPressure));
            if (attackerUpdate.IsFailure)
                return Result<PerfectBlockResult>.Failure(attackerUpdate.Error!);

            attackerState = attackerUpdate.Value.State;
        }

        return Result<PerfectBlockResult>.Success(new PerfectBlockResult(
            defenderUpdate.Value.State,
            attackerState,
            resonance));
    }
}
