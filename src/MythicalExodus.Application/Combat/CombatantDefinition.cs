using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Authoritative combat-entry data supplied by the owning character, enemy,
/// or encounter-content system. An empty Vitality profile uses the derived
/// single-bar maximum; explicit values support enemy and multi-bar boss profiles.
/// </summary>
public sealed class CombatantDefinition
{
    private readonly decimal[] _vitalityBarMaximums;
    private readonly IReadOnlyList<decimal> _readOnlyVitalityBarMaximums;

    public CombatantDefinition(
        EntityId entityId,
        CombatantRole role,
        CharacterAttributes attributes,
        decimal impactDebtCapacity,
        decimal impactDebtDecayTimeSeconds,
        IEnumerable<decimal>? vitalityBarMaximums = null,
        decimal? maximumPosture = null,
        bool hasShield = false,
        decimal equipmentAbsorptionLog = 0m,
        decimal guardAlignmentLog = 0m,
        StatModifierSet? modifiers = null,
        CombatBodyCollisionMap? bodyCollisionMap = null)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A combatant definition requires a valid entity identifier.", nameof(entityId));
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));
        ArgumentNullException.ThrowIfNull(attributes);
        if (impactDebtCapacity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(impactDebtCapacity));
        if (impactDebtDecayTimeSeconds <= 0m)
            throw new ArgumentOutOfRangeException(nameof(impactDebtDecayTimeSeconds));
        if (maximumPosture is <= 0m)
            throw new ArgumentOutOfRangeException(nameof(maximumPosture));
        if (equipmentAbsorptionLog < 0m)
            throw new ArgumentOutOfRangeException(nameof(equipmentAbsorptionLog));
        if (guardAlignmentLog < 0m)
            throw new ArgumentOutOfRangeException(nameof(guardAlignmentLog));

        _vitalityBarMaximums = vitalityBarMaximums?.ToArray() ?? [];
        if (_vitalityBarMaximums.Any(value => value <= 0m))
            throw new ArgumentOutOfRangeException(nameof(vitalityBarMaximums),
                "Configured Vitality bars must have positive maxima.");
        _readOnlyVitalityBarMaximums = Array.AsReadOnly(_vitalityBarMaximums);

        EntityId = entityId;
        Role = role;
        Attributes = attributes;
        ImpactDebtCapacity = impactDebtCapacity;
        ImpactDebtDecayTimeSeconds = impactDebtDecayTimeSeconds;
        MaximumPosture = maximumPosture;
        HasShield = hasShield;
        EquipmentAbsorptionLog = equipmentAbsorptionLog;
        GuardAlignmentLog = guardAlignmentLog;
        Modifiers = modifiers ?? StatModifierSet.Empty;
        BodyCollisionMap = bodyCollisionMap;
    }

    public EntityId EntityId { get; }
    public CombatantRole Role { get; }
    public CharacterAttributes Attributes { get; }
    public decimal ImpactDebtCapacity { get; }
    public decimal ImpactDebtDecayTimeSeconds { get; }
    public IReadOnlyList<decimal> VitalityBarMaximums => _readOnlyVitalityBarMaximums;
    public decimal? MaximumPosture { get; }
    public bool HasShield { get; }
    public decimal EquipmentAbsorptionLog { get; }
    public decimal GuardAlignmentLog { get; }
    public StatModifierSet Modifiers { get; }
    public CombatBodyCollisionMap? BodyCollisionMap { get; }

    public static CombatantDefinition ForPlayer(
        PlayerCharacter player,
        decimal impactDebtCapacity,
        decimal impactDebtDecayTimeSeconds,
        bool hasShield = false,
        decimal equipmentAbsorptionLog = 0m,
        decimal guardAlignmentLog = 0m,
        StatModifierSet? modifiers = null,
        CombatBodyCollisionMap? bodyCollisionMap = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.IsActive)
            throw new ArgumentException("A removed player character cannot enter combat.", nameof(player));

        return new CombatantDefinition(
            player.Id,
            CombatantRole.Player,
            player.Attributes,
            impactDebtCapacity,
            impactDebtDecayTimeSeconds,
            hasShield: hasShield,
            equipmentAbsorptionLog: equipmentAbsorptionLog,
            guardAlignmentLog: guardAlignmentLog,
            modifiers: modifiers,
            bodyCollisionMap: bodyCollisionMap);
    }
}
