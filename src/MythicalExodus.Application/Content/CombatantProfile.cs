using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Content;

/// <summary>
/// Immutable authored combatant profile. It contains reusable content data but
/// no runtime entity identity or mutable combat state.
/// </summary>
public sealed class CombatantProfile
{
    private readonly decimal[] _vitalityBarMaximums;
    private readonly IReadOnlyList<decimal> _readOnlyVitalityBarMaximums;

    public CombatantProfile(
        ContentId id,
        int version,
        CombatantRole role,
        CharacterAttributes attributes,
        decimal impactDebtCapacity,
        decimal impactDebtDecayTimeSeconds,
        IEnumerable<decimal>? vitalityBarMaximums = null,
        decimal? maximumPosture = null,
        bool hasShield = false,
        decimal equipmentAbsorptionLog = 0m,
        decimal guardAlignmentLog = 0m,
        CombatBodyCollisionMap? bodyCollisionMap = null)
    {
        if (!id.IsValid)
            throw new ArgumentException("A valid content identifier is required.", nameof(id));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(impactDebtCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(impactDebtDecayTimeSeconds);
        if (maximumPosture is <= 0m)
            throw new ArgumentOutOfRangeException(nameof(maximumPosture));
        ArgumentOutOfRangeException.ThrowIfNegative(equipmentAbsorptionLog);
        ArgumentOutOfRangeException.ThrowIfNegative(guardAlignmentLog);

        _vitalityBarMaximums = vitalityBarMaximums?.ToArray() ?? [];
        if (_vitalityBarMaximums.Any(value => value <= 0m))
            throw new ArgumentOutOfRangeException(nameof(vitalityBarMaximums),
                "Configured Vitality bars must have positive maxima.");
        _readOnlyVitalityBarMaximums = Array.AsReadOnly(_vitalityBarMaximums);

        Id = id;
        Version = version;
        Role = role;
        Attributes = attributes;
        ImpactDebtCapacity = impactDebtCapacity;
        ImpactDebtDecayTimeSeconds = impactDebtDecayTimeSeconds;
        MaximumPosture = maximumPosture;
        HasShield = hasShield;
        EquipmentAbsorptionLog = equipmentAbsorptionLog;
        GuardAlignmentLog = guardAlignmentLog;
        BodyCollisionMap = bodyCollisionMap;
    }

    public ContentId Id { get; }
    public int Version { get; }
    public CombatantRole Role { get; }
    public CharacterAttributes Attributes { get; }
    public decimal ImpactDebtCapacity { get; }
    public decimal ImpactDebtDecayTimeSeconds { get; }
    public IReadOnlyList<decimal> VitalityBarMaximums => _readOnlyVitalityBarMaximums;
    public decimal? MaximumPosture { get; }
    public bool HasShield { get; }
    public decimal EquipmentAbsorptionLog { get; }
    public decimal GuardAlignmentLog { get; }
    public CombatBodyCollisionMap? BodyCollisionMap { get; }

    public CombatantDefinition CreateDefinition(EntityId entityId) =>
        new(
            entityId,
            Role,
            Attributes,
            ImpactDebtCapacity,
            ImpactDebtDecayTimeSeconds,
            _vitalityBarMaximums,
            MaximumPosture,
            HasShield,
            EquipmentAbsorptionLog,
            GuardAlignmentLog,
            bodyCollisionMap: BodyCollisionMap);
}
