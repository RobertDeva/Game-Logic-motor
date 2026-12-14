using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text.Json;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

public enum CombatantRole
{
    Player = 0,
    Enemy = 1
}

public enum CombatActionCategory
{
    PlayerNormalAttack = 0,
    PlayerCombatArt = 1,
    EnemyAttack = 2
}

public enum CombatAttackClass
{
    Slash = 0,
    Thrust = 1,
    Sweep = 2,
    Grab = 3,
    Area = 4,
    Other = 5
}

public enum CombatDefenseResponse
{
    None = 0,
    NormalBlock = 1,
    PerfectBlock = 2
}

/// <summary>
/// One content-defined damage component. Physical classification controls the
/// block/resonance route; optional energy metadata enables the directed affinity matrix.
/// </summary>
public sealed record CombatAttackDamageComponent
{
    public CombatAttackDamageComponent(
        DamageTypeId damageType,
        OffensiveDamageComponentDefinition definition,
        bool isPhysical = false,
        EnergyType? attackerEnergy = null,
        EnergyType? defenderEnergy = null,
        bool criticalHitConfirmed = false,
        bool isContextualCounterattack = false)
    {
        if (!damageType.IsValid)
            throw new ArgumentException("A valid damage type is required.", nameof(damageType));
        if (attackerEnergy.HasValue != defenderEnergy.HasValue)
            throw new ArgumentException("Both attacker and defender energy types must be supplied together.");
        if (attackerEnergy.HasValue &&
            (!Enum.IsDefined(attackerEnergy.Value) || !Enum.IsDefined(defenderEnergy!.Value)))
            throw new ArgumentOutOfRangeException(nameof(attackerEnergy), "Energy affinity types must be defined.");

        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        DamageType = damageType;
        IsPhysical = isPhysical;
        AttackerEnergy = attackerEnergy;
        DefenderEnergy = defenderEnergy;
        CriticalHitConfirmed = criticalHitConfirmed;
        IsContextualCounterattack = isContextualCounterattack;
    }

    public DamageTypeId DamageType { get; }
    public OffensiveDamageComponentDefinition Definition { get; }
    public bool IsPhysical { get; }
    public EnergyType? AttackerEnergy { get; }
    public EnergyType? DefenderEnergy { get; }
    /// <summary>Set only after an upstream critical-chance resolver has confirmed the hit.</summary>
    public bool CriticalHitConfirmed { get; }
    /// <summary>Set only after the contextual counterattack window has been validated.</summary>
    public bool IsContextualCounterattack { get; }
}

/// <summary>
/// Content-declared response permissions for one attack definition. Perfect block
/// is restricted to slashes and thrusts by COMBAT-002; sweeps, grabs and area
/// attacks cannot be blocked under COMBAT-004.
/// </summary>
public sealed record CombatAttackResponseDefinition
{
    public CombatAttackResponseDefinition(
        CombatAttackClass attackClass,
        bool allowsNormalBlock,
        bool allowsPerfectBlock)
    {
        if (!Enum.IsDefined(attackClass))
            throw new ArgumentOutOfRangeException(nameof(attackClass));

        if (attackClass is CombatAttackClass.Sweep or CombatAttackClass.Grab or CombatAttackClass.Area &&
            (allowsNormalBlock || allowsPerfectBlock))
        {
            throw new ArgumentException(
                "Sweeps, grabs and area attacks cannot be blocked under the approved response matrix.");
        }

        if (allowsPerfectBlock && attackClass is not (CombatAttackClass.Slash or CombatAttackClass.Thrust))
        {
            throw new ArgumentException(
                "Perfect block is only available against slashes and thrusts.");
        }

        AttackClass = attackClass;
        AllowsNormalBlock = allowsNormalBlock;
        AllowsPerfectBlock = allowsPerfectBlock;
    }

    public CombatAttackClass AttackClass { get; }
    public bool AllowsNormalBlock { get; }
    public bool AllowsPerfectBlock { get; }
}

/// <summary>
/// Immutable combatant data required to resolve one impact. Derived contracts
/// are supplied by the authoritative derived-statistics calculation; current
/// resources and impact debt are supplied by the combat state owner.
/// </summary>
public sealed record CombatantImpactContext
{
    public CombatantImpactContext(
        EntityId entityId,
        CombatantRole role,
        CharacterAttributes attributes,
        CombatantResourceState resources,
        DefenseStatisticsContract defenseStatistics,
        PostureResonanceStatisticsContract postureStatistics,
        OffensiveStatisticsContract offensiveStatistics,
        bool hasShield = false,
        decimal equipmentAbsorptionLog = 0m,
        decimal guardAlignmentLog = 0m,
        decimal impactDebt = 0m,
        decimal debtCapacity = 1m,
        decimal debtDecayTimeSeconds = 1m,
        long stateRevision = 0)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A combatant requires a valid entity identifier.", nameof(entityId));
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(defenseStatistics);
        ArgumentNullException.ThrowIfNull(postureStatistics);
        ArgumentNullException.ThrowIfNull(offensiveStatistics);
        if (impactDebt < 0m || impactDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(impactDebt));
        if (debtCapacity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtCapacity));
        if (debtDecayTimeSeconds <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtDecayTimeSeconds));
        ArgumentOutOfRangeException.ThrowIfNegative(stateRevision);

        EntityId = entityId;
        Role = role;
        Attributes = attributes;
        Resources = resources;
        DefenseStatistics = defenseStatistics;
        PostureStatistics = postureStatistics;
        OffensiveStatistics = offensiveStatistics;
        HasShield = hasShield;
        EquipmentAbsorptionLog = equipmentAbsorptionLog;
        GuardAlignmentLog = guardAlignmentLog;
        ImpactDebt = impactDebt;
        DebtCapacity = debtCapacity;
        DebtDecayTimeSeconds = debtDecayTimeSeconds;
        StateRevision = stateRevision;
    }

    public EntityId EntityId { get; }
    public CombatantRole Role { get; }
    public CharacterAttributes Attributes { get; }
    public CombatantResourceState Resources { get; }
    public DefenseStatisticsContract DefenseStatistics { get; }
    public PostureResonanceStatisticsContract PostureStatistics { get; }
    public OffensiveStatisticsContract OffensiveStatistics { get; }
    public bool HasShield { get; }
    public decimal EquipmentAbsorptionLog { get; }
    public decimal GuardAlignmentLog { get; }
    public decimal ImpactDebt { get; }
    public decimal DebtCapacity { get; }
    public decimal DebtDecayTimeSeconds { get; }
    /// <summary>Authoritative temporal-store revision used for atomic impact commits.</summary>
    public long StateRevision { get; }

    public ImpactRecipientProfile CreateImpactRecipientProfile() =>
        new(
            PostureStatistics.PostureStability.Value,
            EquipmentAbsorptionLog,
            GuardAlignmentLog,
            ImpactDebt,
            DebtCapacity,
            DebtDecayTimeSeconds);

    /// <summary>
    /// Rebuilds this immutable combatant context with the latest authoritative
    /// resources, structural debt and revision while retaining derived combat data.
    /// </summary>
    public CombatantImpactContext WithTemporalState(
        CombatantResourceState resources,
        decimal impactDebt,
        decimal debtCapacity,
        decimal debtDecayTimeSeconds,
        long stateRevision) =>
        new(
            EntityId,
            Role,
            Attributes,
            resources,
            DefenseStatistics,
            PostureStatistics,
            OffensiveStatistics,
            HasShield,
            EquipmentAbsorptionLog,
            GuardAlignmentLog,
            impactDebt,
            debtCapacity,
            debtDecayTimeSeconds,
            stateRevision);
}

/// <summary>Complete immutable input for one combat impact resolution.</summary>
public sealed class CombatImpactResolutionRequest
{
    private readonly CombatAttackDamageComponent[] _components;
    private readonly IReadOnlyList<CombatAttackDamageComponent> _readOnlyComponents;
    private readonly IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> _resistanceProfiles;
    private readonly CombatImpactContact[] _contacts;
    private readonly IReadOnlyList<CombatImpactContact> _readOnlyContacts;

    public CombatImpactResolutionRequest(
        CombatantImpactContext attacker,
        CombatantImpactContext defender,
        CombatActionCategory actionCategory,
        IEnumerable<CombatAttackDamageComponent> components,
        IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> resistanceProfiles,
        CombatAttackResponseDefinition attackResponseDefinition,
        CombatDefenseResponse defenseResponse,
        bool wasWithinPerfectWindow,
        decimal attackSignatureLog,
        ImpactResonanceParameters resonanceParameters,
        Guid? impactId = null,
        decimal executionQualityMultiplier = 1m,
        IEnumerable<CombatImpactContact>? contacts = null)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (attacker.EntityId == defender.EntityId)
            throw new ArgumentException("Attacker and defender must be different combatants.");
        if (!Enum.IsDefined(actionCategory))
            throw new ArgumentOutOfRangeException(nameof(actionCategory));
        if (!Enum.IsDefined(defenseResponse))
            throw new ArgumentOutOfRangeException(nameof(defenseResponse));
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(resistanceProfiles);
        ArgumentNullException.ThrowIfNull(attackResponseDefinition);
        ArgumentNullException.ThrowIfNull(resonanceParameters);
        if (executionQualityMultiplier < 0m || executionQualityMultiplier > 1m)
            throw new ArgumentOutOfRangeException(nameof(executionQualityMultiplier));

        if (actionCategory is CombatActionCategory.PlayerNormalAttack or CombatActionCategory.PlayerCombatArt &&
            attacker.Role != CombatantRole.Player)
            throw new ArgumentException("Player attack categories require a player attacker.", nameof(attacker));
        if (actionCategory == CombatActionCategory.EnemyAttack && attacker.Role != CombatantRole.Enemy)
            throw new ArgumentException("Enemy attack category requires an enemy attacker.", nameof(attacker));

        _components = components.ToArray();
        if (_components.Length == 0 || _components.Any(component => component is null))
            throw new ArgumentException("At least one non-null attack component is required.", nameof(components));
        _readOnlyComponents = Array.AsReadOnly(_components);
        _resistanceProfiles = new System.Collections.ObjectModel.ReadOnlyDictionary<DamageTypeId, DamageResistanceProfile>(
            new Dictionary<DamageTypeId, DamageResistanceProfile>(resistanceProfiles));
        _contacts = contacts?.ToArray() ?? [];
        if (_contacts.Any(contact => contact is null))
            throw new ArgumentException("Impact contacts cannot contain null entries.", nameof(contacts));
        _readOnlyContacts = Array.AsReadOnly(_contacts);

        Attacker = attacker;
        Defender = defender;
        ActionCategory = actionCategory;
        AttackResponseDefinition = attackResponseDefinition;
        DefenseResponse = defenseResponse;
        WasWithinPerfectWindow = wasWithinPerfectWindow;
        AttackSignatureLog = attackSignatureLog;
        ResonanceParameters = resonanceParameters;
        ExecutionQualityMultiplier = executionQualityMultiplier;
        ContentFingerprint = CreateContentFingerprint();
        ImpactId = impactId ?? CreateStableRequestId();
        if (ImpactId == Guid.Empty)
            throw new ArgumentException("An impact requires a non-empty stable identifier.", nameof(impactId));
    }

    public CombatantImpactContext Attacker { get; }
    public CombatantImpactContext Defender { get; }
    public CombatActionCategory ActionCategory { get; }
    public IReadOnlyList<CombatAttackDamageComponent> Components => _readOnlyComponents;
    public IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> ResistanceProfiles => _resistanceProfiles;
    public CombatAttackResponseDefinition AttackResponseDefinition { get; }
    public CombatDefenseResponse DefenseResponse { get; }
    public bool WasWithinPerfectWindow { get; }
    public decimal AttackSignatureLog { get; }
    public ImpactResonanceParameters ResonanceParameters { get; }
    /// <summary>Measured cut/thrust execution-quality multiplier applied before defense; defaults to one.</summary>
    public decimal ExecutionQualityMultiplier { get; }
    public IReadOnlyList<CombatImpactContact> Contacts => _readOnlyContacts;
    /// <summary>Stable identity retained when the same impact is retried.</summary>
    public Guid ImpactId { get; }
    /// <summary>Canonical SHA-256 fingerprint of the complete request intent, independent of its ImpactId.</summary>
    public string ContentFingerprint { get; }

    private string CreateContentFingerprint()
    {
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Attacker = new
            {
                Id = Attacker.EntityId.Value,
                Attacker.Role,
                Attacker.Attributes,
                Attacker.DefenseStatistics,
                Attacker.PostureStatistics,
                Attacker.OffensiveStatistics,
                Attacker.HasShield,
                Attacker.EquipmentAbsorptionLog,
                Attacker.GuardAlignmentLog,
                Attacker.DebtCapacity,
                Attacker.DebtDecayTimeSeconds
            },
            Defender = new
            {
                Id = Defender.EntityId.Value,
                Defender.Role,
                Defender.Attributes,
                Defender.DefenseStatistics,
                Defender.PostureStatistics,
                Defender.OffensiveStatistics,
                Defender.HasShield,
                Defender.EquipmentAbsorptionLog,
                Defender.GuardAlignmentLog,
                Defender.DebtCapacity,
                Defender.DebtDecayTimeSeconds
            },
            ActionCategory,
            Components = _components,
            ResistanceProfiles = _resistanceProfiles.OrderBy(pair => pair.Key.Value).ToArray(),
            AttackResponseDefinition,
            DefenseResponse,
            WasWithinPerfectWindow,
            AttackSignatureLog,
            ResonanceParameters,
            ExecutionQualityMultiplier,
            Contacts = _contacts
        });
        return Convert.ToHexString(SHA256.HashData(canonical));
    }

    private Guid CreateStableRequestId() =>
        new(Convert.FromHexString(ContentFingerprint).AsSpan(0, 16));

    /// <summary>Replaces the provisional identity with the host's deterministic tick/ordinal identity.</summary>
    public CombatImpactResolutionRequest WithImpactId(Guid impactId)
    {
        if (impactId == Guid.Empty)
            throw new ArgumentException("An impact requires a non-empty stable identifier.", nameof(impactId));
        return new CombatImpactResolutionRequest(
            Attacker, Defender, ActionCategory, _components, _resistanceProfiles,
            AttackResponseDefinition, DefenseResponse, WasWithinPerfectWindow,
            AttackSignatureLog, ResonanceParameters, impactId, ExecutionQualityMultiplier, _contacts);
    }

    /// <summary>Creates the same impact request with refreshed participant snapshots and the same ImpactId.</summary>
    public CombatImpactResolutionRequest WithCombatants(
        CombatantImpactContext attacker,
        CombatantImpactContext defender) =>
        new(
            attacker,
            defender,
            ActionCategory,
            _components,
            _resistanceProfiles,
            AttackResponseDefinition,
            DefenseResponse,
            WasWithinPerfectWindow,
            AttackSignatureLog,
            ResonanceParameters,
            ImpactId,
            ExecutionQualityMultiplier,
            _contacts);

    /// <summary>Creates the same impact with a validated physical execution-quality multiplier.</summary>
    public CombatImpactResolutionRequest WithExecutionQualityMultiplier(decimal multiplier) =>
        new(
            Attacker,
            Defender,
            ActionCategory,
            _components,
            _resistanceProfiles,
            AttackResponseDefinition,
            DefenseResponse,
            WasWithinPerfectWindow,
            AttackSignatureLog,
            ResonanceParameters,
            ImpactId,
            multiplier,
            _contacts);

    /// <summary>Creates the same impact with the actual contacts discovered by spatial detection.</summary>
    public CombatImpactResolutionRequest WithContacts(IEnumerable<CombatImpactContact> contacts) =>
        new(
            Attacker,
            Defender,
            ActionCategory,
            _components,
            _resistanceProfiles,
            AttackResponseDefinition,
            DefenseResponse,
            WasWithinPerfectWindow,
            AttackSignatureLog,
            ResonanceParameters,
            ImpactId,
            ExecutionQualityMultiplier,
            contacts);

    /// <summary>Creates the same impact with a defense response resolved from the same-tick input intent.</summary>
    public CombatImpactResolutionRequest WithDefenseResponse(
        CombatDefenseResponse defenseResponse,
        bool wasWithinPerfectWindow) =>
        new(
            Attacker,
            Defender,
            ActionCategory,
            _components,
            _resistanceProfiles,
            AttackResponseDefinition,
            defenseResponse,
            wasWithinPerfectWindow,
            AttackSignatureLog,
            ResonanceParameters,
            ImpactId,
            ExecutionQualityMultiplier,
            _contacts);
}

/// <summary>Complete calculation and resource-application result for one impact.</summary>
public sealed class CombatImpactResolutionResult
{
    private readonly EnergyAffinityResult[] _affinities;
    private readonly IReadOnlyList<EnergyAffinityResult> _readOnlyAffinities;
    private readonly CombatImpactContact[] _contacts;
    private readonly IReadOnlyList<CombatImpactContact> _readOnlyContacts;

    [JsonConstructor]
    public CombatImpactResolutionResult(
        OffensiveDamageCalculationResult offense,
        IReadOnlyList<EnergyAffinityResult> affinities,
        DefensiveDamageCalculationResult? defense,
        ImpactResonanceResult? resonance,
        CombatImpactResult defenderImpact,
        CombatImpactResult? attackerImpact,
        decimal damageBeforeActionCap,
        decimal damageAfterActionCap,
        bool actionDamageCapApplied,
        decimal defenderDirectPosturePressure,
        decimal defenderBlockedPosturePressure,
        decimal attackerBlockedPosturePressure,
        decimal defenderImpactDebt,
        decimal attackerImpactDebt,
        IReadOnlyList<CombatImpactContact>? contacts = null)
        : this(
            offense,
            (IEnumerable<EnergyAffinityResult>)affinities,
            defense,
            resonance,
            defenderImpact,
            attackerImpact,
            damageBeforeActionCap,
            damageAfterActionCap,
            actionDamageCapApplied,
            defenderDirectPosturePressure,
            defenderBlockedPosturePressure,
            attackerBlockedPosturePressure,
            defenderImpactDebt,
            attackerImpactDebt,
            contacts)
    {
    }

    public CombatImpactResolutionResult(
        OffensiveDamageCalculationResult offense,
        IEnumerable<EnergyAffinityResult> affinities,
        DefensiveDamageCalculationResult? defense,
        ImpactResonanceResult? resonance,
        CombatImpactResult defenderImpact,
        CombatImpactResult? attackerImpact,
        decimal damageBeforeActionCap,
        decimal damageAfterActionCap,
        bool actionDamageCapApplied,
        decimal defenderDirectPosturePressure,
        decimal defenderBlockedPosturePressure,
        decimal attackerBlockedPosturePressure,
        decimal defenderImpactDebt,
        decimal attackerImpactDebt,
        IEnumerable<CombatImpactContact>? contacts = null)
    {
        ArgumentNullException.ThrowIfNull(offense);
        ArgumentNullException.ThrowIfNull(affinities);
        ArgumentNullException.ThrowIfNull(defenderImpact);
        ArgumentOutOfRangeException.ThrowIfNegative(damageBeforeActionCap);
        ArgumentOutOfRangeException.ThrowIfNegative(damageAfterActionCap);
        ArgumentOutOfRangeException.ThrowIfNegative(defenderDirectPosturePressure);
        ArgumentOutOfRangeException.ThrowIfNegative(defenderBlockedPosturePressure);
        ArgumentOutOfRangeException.ThrowIfNegative(attackerBlockedPosturePressure);

        _affinities = affinities.ToArray();
        _readOnlyAffinities = Array.AsReadOnly(_affinities);
        _contacts = contacts?.ToArray() ?? [];
        if (_contacts.Any(contact => contact is null))
            throw new ArgumentException("Impact contacts cannot contain null entries.", nameof(contacts));
        _readOnlyContacts = Array.AsReadOnly(_contacts);
        Offense = offense;
        Defense = defense;
        Resonance = resonance;
        DefenderImpact = defenderImpact;
        AttackerImpact = attackerImpact;
        DamageBeforeActionCap = damageBeforeActionCap;
        DamageAfterActionCap = damageAfterActionCap;
        ActionDamageCapApplied = actionDamageCapApplied;
        DefenderDirectPosturePressure = defenderDirectPosturePressure;
        DefenderBlockedPosturePressure = defenderBlockedPosturePressure;
        AttackerBlockedPosturePressure = attackerBlockedPosturePressure;
        DefenderImpactDebt = defenderImpactDebt;
        AttackerImpactDebt = attackerImpactDebt;
        Contacts = _readOnlyContacts;
    }

    public OffensiveDamageCalculationResult Offense { get; }
    public IReadOnlyList<EnergyAffinityResult> Affinities => _readOnlyAffinities;
    public DefensiveDamageCalculationResult? Defense { get; }
    public ImpactResonanceResult? Resonance { get; }
    public CombatImpactResult DefenderImpact { get; }
    public CombatImpactResult? AttackerImpact { get; }
    public decimal DamageBeforeActionCap { get; }
    public decimal DamageAfterActionCap { get; }
    public bool ActionDamageCapApplied { get; }
    public decimal DefenderDirectPosturePressure { get; }
    public decimal DefenderBlockedPosturePressure { get; }
    public decimal AttackerBlockedPosturePressure { get; }
    public decimal DefenderImpactDebt { get; }
    public decimal AttackerImpactDebt { get; }
    public IReadOnlyList<CombatImpactContact> Contacts { get; }
}
