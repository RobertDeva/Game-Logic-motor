using System.Text.Json;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Stable section codecs for the three player-owned state domains currently
/// persisted by the legacy shared store. The payloads contain data contracts,
/// never runtime object graphs.
/// </summary>
public static class PlayerSaveSectionCodec
{
    public const string CharacterSectionId = "player.characters";
    public const string SoulWalletSectionId = "player.souls";
    public const string EnergySectionId = "player.energies";
    public const string SoulRewardReceiptsSectionId = "player.soul-reward-receipts";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new();

    public static ISaveSectionExporter CreateCharacterExporter(IPlayerCharacterRepository repository) =>
        new Exporter<CharacterRecord>(CharacterSectionId, () =>
        {
            ArgumentNullException.ThrowIfNull(repository);
            return repository.LoadAll().Select(character => new CharacterRecord(
                character.Id.ToString(),
                character.Class.ToString(),
                ToAttributes(character.InitialAttributes),
                ToAttributes(character.Attributes),
                character.IsActive)).ToArray();
        });

    public static ISaveSectionExporter CreateSoulWalletExporter(ISoulWalletRepository repository) =>
        new Exporter<SoulWalletRecord>(SoulWalletSectionId, () =>
        {
            ArgumentNullException.ThrowIfNull(repository);
            return repository.LoadAllWallets().Select(wallet => new SoulWalletRecord(
                wallet.PlayerId.ToString(), wallet.Balance, wallet.Revision)).ToArray();
        });

    public static ISaveSectionExporter CreateEnergyExporter(IPlayerEnergyStateRepository repository) =>
        new Exporter<EnergyRecord>(EnergySectionId, () =>
        {
            ArgumentNullException.ThrowIfNull(repository);
            return repository.LoadAllEnergyStates().Select(state => new EnergyRecord(
                state.PlayerId.ToString(),
                state.Revision,
                ToPool(state.Aura), ToPool(state.Mana), ToPool(state.Prana),
                ToPool(state.NaturalEnergy), state.NaturalEnergyUnlocked,
                ToPool(state.AstralPower), state.AstralPowerUnlocked,
                ToPool(state.AbyssalEnergy), state.AbyssalEnergyUnlocked)).ToArray();
        });

    public static ISaveSectionExporter CreateSoulRewardReceiptExporter(
        Func<IReadOnlyList<SoulRewardReceipt>> loadReceipts) =>
        new Exporter<SoulRewardReceiptRecord>(SoulRewardReceiptsSectionId, () =>
        {
            ArgumentNullException.ThrowIfNull(loadReceipts);
            return loadReceipts().OrderBy(receipt => receipt.ReceiptId)
                .Select(receipt => new SoulRewardReceiptRecord(
                    receipt.ReceiptId.ToString("D"), receipt.RewardEventId.ToString("D"),
                    receipt.PlayerId.ToString(), receipt.Source, receipt.Amount)).ToArray();
        });

    public static IReadOnlyList<SoulRewardReceipt> ReadSoulRewardReceipts(SaveSectionData section)
    {
        ValidateSection(section, SoulRewardReceiptsSectionId);
        var records = Deserialize<SoulRewardReceiptRecord[]>(section.Payload);
        var receipts = new List<SoulRewardReceipt>(records.Length);
        var ids = new HashSet<Guid>();
        var rewardEventIds = new HashSet<Guid>();
        foreach (var record in records)
        {
            if (!Guid.TryParse(record.ReceiptId, out var receiptId) || receiptId == Guid.Empty)
                throw new InvalidDataException($"Invalid Soul reward receipt identifier '{record.ReceiptId}'.");
            if (!ids.Add(receiptId))
                throw new InvalidDataException($"Duplicate Soul reward receipt '{receiptId}'.");
            if (!Guid.TryParse(record.RewardEventId, out var rewardEventId) || rewardEventId == Guid.Empty)
                throw new InvalidDataException($"Invalid canonical reward-event identifier '{record.RewardEventId}'.");
            if (!rewardEventIds.Add(rewardEventId))
                throw new InvalidDataException($"Duplicate canonical Soul reward event '{rewardEventId}'.");
            if (!Guid.TryParse(record.PlayerId, out var playerGuid) || playerGuid == Guid.Empty)
                throw new InvalidDataException($"Invalid player identifier '{record.PlayerId}' in Soul reward receipt.");
            try
            {
                receipts.Add(new SoulRewardReceipt(receiptId, rewardEventId,
                    new EntityId(playerGuid), record.Source, record.Amount));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Soul reward receipt '{receiptId}' violates domain invariants.", exception);
            }
        }
        return Array.AsReadOnly(receipts.ToArray());
    }

    public static IReadOnlyList<PlayerCharacter> ReadCharacters(SaveSectionData section)
    {
        ValidateSection(section, CharacterSectionId);
        var records = Deserialize<CharacterRecord[]>(section.Payload);
        var characters = new List<PlayerCharacter>(records.Length);
        var ids = new HashSet<EntityId>();
        foreach (var record in records)
        {
            var id = ParseEntityId(record.PlayerId);
            if (!ids.Add(id)) throw new InvalidDataException($"Duplicate player character '{id}'.");
            if (!Enum.TryParse<PlayerClass>(record.PlayerClass, false, out var playerClass) || !Enum.IsDefined(playerClass))
                throw new InvalidDataException($"Unknown player class '{record.PlayerClass}'.");
            try
            {
                characters.Add(PlayerCharacter.Restore(id, playerClass,
                    FromAttributes(record.InitialAttributes), FromAttributes(record.Attributes), record.IsActive));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Player character '{id}' violates domain invariants.", exception);
            }
        }
        return Array.AsReadOnly(characters.ToArray());
    }

    public static IReadOnlyList<SoulWallet> ReadSoulWallets(SaveSectionData section)
    {
        ValidateSection(section, SoulWalletSectionId);
        var records = Deserialize<SoulWalletRecord[]>(section.Payload);
        var wallets = new List<SoulWallet>(records.Length);
        var ids = new HashSet<EntityId>();
        foreach (var record in records)
        {
            var id = ParseEntityId(record.PlayerId);
            if (!ids.Add(id)) throw new InvalidDataException($"Duplicate Soul wallet '{id}'.");
            try { wallets.Add(SoulWallet.Restore(id, record.Balance, record.Revision)); }
            catch (ArgumentException exception) { throw new InvalidDataException($"Soul wallet '{id}' violates domain invariants.", exception); }
        }
        return Array.AsReadOnly(wallets.ToArray());
    }

    public static IReadOnlyList<PlayerEnergyState> ReadEnergyStates(SaveSectionData section)
    {
        ValidateSection(section, EnergySectionId);
        var records = Deserialize<EnergyRecord[]>(section.Payload);
        var states = new List<PlayerEnergyState>(records.Length);
        var ids = new HashSet<EntityId>();
        foreach (var record in records)
        {
            var id = ParseEntityId(record.PlayerId);
            if (!ids.Add(id)) throw new InvalidDataException($"Duplicate player energy state '{id}'.");
            try
            {
                states.Add(PlayerEnergyState.Restore(id, record.Revision,
                    FromPool(record.Aura), FromPool(record.Mana), FromPool(record.Prana),
                    FromPool(record.NaturalEnergy), record.NaturalEnergyUnlocked,
                    FromPool(record.AstralPower), record.AstralPowerUnlocked,
                    FromPool(record.AbyssalEnergy), record.AbyssalEnergyUnlocked));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Player energy state '{id}' violates domain invariants.", exception);
            }
        }
        return Array.AsReadOnly(states.ToArray());
    }

    private static void ValidateSection(SaveSectionData section, string expectedId)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (!string.Equals(section.SectionId, expectedId, StringComparison.Ordinal))
            throw new InvalidDataException($"Expected save section '{expectedId}', received '{section.SectionId}'.");
        if (section.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported schema version {section.SchemaVersion} for '{expectedId}'.");
        if (section.Payload.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Save section '{expectedId}' must contain a JSON array.");
    }

    private static T Deserialize<T>(JsonElement payload) =>
        payload.Deserialize<T>(JsonOptions) ?? throw new InvalidDataException("A player save section payload is null.");

    private static EntityId ParseEntityId(string value)
    {
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
            throw new InvalidDataException($"Invalid player entity identifier '{value}'.");
        return new EntityId(id);
    }

    private static AttributesRecord ToAttributes(CharacterAttributes a) =>
        new(a.Vitality, a.Strength, a.Agility, a.Endurance, a.Willpower, a.Rupture, a.Dexterity, a.Harmony);

    private static CharacterAttributes FromAttributes(AttributesRecord a) =>
        new(a.Vitality, a.Strength, a.Agility, a.Endurance, a.Willpower, a.Rupture, a.Dexterity, a.Harmony);

    private static PoolRecord ToPool(ResourcePool pool) => new(pool.Id.Value, pool.Current, pool.Maximum);
    private static ResourcePool FromPool(PoolRecord pool) => new(new ResourceId(pool.Id), pool.Current, pool.Maximum);

    private sealed class Exporter<T>(string sectionId, Func<T[]> capture) : ISaveSectionExporter
    {
        public string SectionId => sectionId;
        public int SchemaVersion => CurrentSchemaVersion;
        public ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(capture(), JsonOptions));
        }
    }

    private sealed record AttributesRecord(int Vitality, int Strength, int Agility, int Endurance,
        int Willpower, int Rupture, int Dexterity, int Harmony);
    private sealed record CharacterRecord(string PlayerId, string PlayerClass, AttributesRecord InitialAttributes,
        AttributesRecord Attributes, bool IsActive);
    private sealed record SoulWalletRecord(string PlayerId, long Balance, long Revision);
    private sealed record PoolRecord(string Id, decimal Current, decimal Maximum);
    private sealed record EnergyRecord(string PlayerId, long Revision,
        PoolRecord Aura, PoolRecord Mana, PoolRecord Prana,
        PoolRecord NaturalEnergy, bool NaturalEnergyUnlocked,
        PoolRecord AstralPower, bool AstralPowerUnlocked,
        PoolRecord AbyssalEnergy, bool AbyssalEnergyUnlocked);
    private sealed record SoulRewardReceiptRecord(string ReceiptId, string RewardEventId, string PlayerId, SoulRewardSource Source, long Amount);
}
