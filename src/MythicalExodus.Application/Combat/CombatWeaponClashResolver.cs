namespace MythicalExodus.Application.Combat;

public enum CombatWeaponClashSeverity
{
    Grazing = 0,
    Controlled = 1,
    Forceful = 2
}

public enum CombatWeaponClashOutcomeKind
{
    ComponentContact = 0,
    Glance = 1,
    DeflectionAdvantage = 2,
    ForcefulDeflectionAdvantage = 3,
    NeutralContact = 4,
    ForcefulNeutralContact = 5
}

public enum CombatWeaponClashAdvantagedSide
{
    None = 0,
    First = 1,
    Second = 2,
    Balanced = 3
}

/// <summary>
/// Deterministic interpretation of geometric weapon-contact evidence.
/// It reports interaction state only: it never applies Vitality/Posture damage,
/// actor impulse, cancellation, or a synthesized weapon pose.
/// </summary>
public sealed record CombatWeaponClashResolution(
    CombatWeaponClashContact Contact,
    CombatWeaponClashSeverity Severity,
    CombatWeaponClashOutcomeKind Outcome,
    CombatWeaponClashAdvantagedSide Advantage,
    bool MayEnterBind);

public static class CombatWeaponClashResolver
{
    public static IReadOnlyList<CombatWeaponClashResolution> Resolve(
        IEnumerable<CombatWeaponClashContact> contacts,
        bool bothActionsAllowBindContinuation = false)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        var ordered = contacts
            .Where(contact => contact is not null)
            .OrderBy(contact => contact.TimeFraction)
            .ThenBy(contact => contact.FirstWeaponPartId, StringComparer.Ordinal)
            .ThenBy(contact => contact.SecondWeaponPartId, StringComparer.Ordinal)
            .ThenBy(contact => contact.Manifold.FirstShapeParameter)
            .ThenBy(contact => contact.Manifold.SecondShapeParameter)
            .Take(1)
            .ToArray();

        var results = new List<CombatWeaponClashResolution>(ordered.Length);
        foreach (var contact in ordered)
        {
            var bladeToBlade = contact.FirstBladeZone.HasValue && contact.SecondBladeZone.HasValue;
            if (!bladeToBlade)
            {
                results.Add(new CombatWeaponClashResolution(
                    contact, ClassifySeverity(contact.Kinematics.ClosingSpeedMetersPerSecond),
                    CombatWeaponClashOutcomeKind.ComponentContact,
                    CombatWeaponClashAdvantagedSide.None, false));
                continue;
            }

            var severity = ClassifySeverity(contact.Kinematics.ClosingSpeedMetersPerSecond);
            var firstLeverage = Leverage(contact.FirstBladeZone!.Value);
            var secondLeverage = Leverage(contact.SecondBladeZone!.Value);
            var advantage = firstLeverage > secondLeverage
                ? CombatWeaponClashAdvantagedSide.First
                : secondLeverage > firstLeverage
                    ? CombatWeaponClashAdvantagedSide.Second
                    : CombatWeaponClashAdvantagedSide.Balanced;

            var outcome = severity switch
            {
                CombatWeaponClashSeverity.Grazing => CombatWeaponClashOutcomeKind.Glance,
                CombatWeaponClashSeverity.Controlled when advantage != CombatWeaponClashAdvantagedSide.Balanced =>
                    CombatWeaponClashOutcomeKind.DeflectionAdvantage,
                CombatWeaponClashSeverity.Forceful when advantage != CombatWeaponClashAdvantagedSide.Balanced =>
                    CombatWeaponClashOutcomeKind.ForcefulDeflectionAdvantage,
                CombatWeaponClashSeverity.Forceful => CombatWeaponClashOutcomeKind.ForcefulNeutralContact,
                _ => CombatWeaponClashOutcomeKind.NeutralContact
            };

            // A grazing touch never establishes a bind. Only a balanced blade contact
            // may enter one, and only when both action definitions explicitly allow it.
            var mayBind = severity != CombatWeaponClashSeverity.Grazing &&
                advantage == CombatWeaponClashAdvantagedSide.Balanced &&
                bothActionsAllowBindContinuation;

            results.Add(new CombatWeaponClashResolution(contact, severity, outcome, advantage, mayBind));
        }

        return Array.AsReadOnly(results.ToArray());
    }

    public static CombatWeaponClashSeverity ClassifySeverity(decimal closingSpeedMetersPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(closingSpeedMetersPerSecond);
        if (closingSpeedMetersPerSecond < 0.5m)
            return CombatWeaponClashSeverity.Grazing;
        if (closingSpeedMetersPerSecond < 2m)
            return CombatWeaponClashSeverity.Controlled;
        return CombatWeaponClashSeverity.Forceful;
    }

    private static decimal Leverage(CombatBladeContactZone zone) => zone switch
    {
        CombatBladeContactZone.Strong => 1m,
        CombatBladeContactZone.Middle => 0.7m,
        CombatBladeContactZone.Weak => 0.4m,
        _ => throw new ArgumentOutOfRangeException(nameof(zone))
    };
}
