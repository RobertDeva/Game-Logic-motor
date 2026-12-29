using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Application.Characters;

/// <summary>Result of creating a new player with its initial wallet and energy pools.</summary>
public sealed record PlayerCharacterCreationResult(
    PlayerCharacter Character,
    SoulWallet SoulWallet,
    PlayerEnergyState EnergyState);

/// <summary>
/// Creates the initial player-owned aggregate from the approved class baseline and
/// the authoritative derived-statistics calculator. The starting Soul balance is
/// explicit because its game-design value belongs to the host.
/// </summary>
public sealed class PlayerCharacterCreationService
{
    private readonly IPlayerCharacterCreationTransactionStore _transactionStore;
    private readonly DerivedStatisticsCalculator _statisticsCalculator;
    private readonly DerivedStatisticsContractFactory _contractFactory;

    public PlayerCharacterCreationService(
        IPlayerCharacterCreationTransactionStore transactionStore,
        DerivedStatisticsCalculator? statisticsCalculator = null,
        DerivedStatisticsContractFactory? contractFactory = null)
    {
        _transactionStore = transactionStore ?? throw new ArgumentNullException(nameof(transactionStore));
        _statisticsCalculator = statisticsCalculator ?? new DerivedStatisticsCalculator();
        _contractFactory = contractFactory ?? new DerivedStatisticsContractFactory();
    }

    public Result<PlayerCharacterCreationResult> Create(
        EntityId playerId,
        PlayerClass playerClass,
        long initialSoulBalance)
    {
        if (playerId.IsEmpty)
            return Failure("character.creation.invalid_identity", "A valid player identity is required.");
        if (!Enum.IsDefined(playerClass))
            return Failure("character.creation.invalid_class", "The requested player class is not defined.");
        if (initialSoulBalance < 0)
            return Failure("character.creation.invalid_soul_balance", "The initial Soul balance cannot be negative.");

        var attributes = PlayerClassDefaults.GetInitialAttributes(playerClass);
        var character = new PlayerCharacter(playerId, playerClass, attributes);
        var resourceStatistics = _contractFactory
            .Create(_statisticsCalculator.Calculate(attributes))
            .Resources;
        var energyState = PlayerEnergyState.Create(playerId, resourceStatistics);
        var soulWallet = SoulWallet.Create(playerId, initialSoulBalance);

        if (!_transactionStore.TryCreatePlayerAggregate(character, soulWallet, energyState))
            return Failure(
                "character.creation.conflict",
                "The player identity or one of its initial records already exists, or the save slot changed concurrently.");

        return Result<PlayerCharacterCreationResult>.Success(
            new PlayerCharacterCreationResult(character, soulWallet, energyState));
    }

    private static Result<PlayerCharacterCreationResult> Failure(string code, string message) =>
        Result<PlayerCharacterCreationResult>.Failure(new GameError(code, message));
}
