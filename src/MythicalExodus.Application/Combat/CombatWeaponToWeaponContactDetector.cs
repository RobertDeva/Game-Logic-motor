using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

public enum CombatBladeContactZone
{
    Strong = 0,
    Middle = 1,
    Weak = 2
}

public sealed record CombatWeaponClashContact(
    string FirstWeaponPartId,
    string SecondWeaponPartId,
    CombatContactManifold Manifold,
    CombatContactKinematics Kinematics,
    CombatBladeContactZone? FirstBladeZone,
    CombatBladeContactZone? SecondBladeZone)
{
    public decimal TimeFraction { get; init; }
}

/// <summary>
/// Detects weapon-to-weapon contact from the two complete weapon geometries.
/// Martial movements do not preselect the contacting weapon surfaces.
/// </summary>
public static class CombatWeaponToWeaponContactDetector
{
    public static CombatBladeContactZone ClassifyBladeContact(decimal guardToTipParameter)
    {
        if (guardToTipParameter < 0m || guardToTipParameter > 1m)
            throw new ArgumentOutOfRangeException(nameof(guardToTipParameter));
        if (guardToTipParameter < 0.35m)
            return CombatBladeContactZone.Strong;
        if (guardToTipParameter < 0.70m)
            return CombatBladeContactZone.Middle;
        return CombatBladeContactZone.Weak;
    }

    public static IReadOnlyList<CombatWeaponClashContact> FindSweptContacts(
        CombatWeaponCollisionProfile firstProfile,
        CombatWeaponPose previousFirstPose,
        CombatWeaponPose currentFirstPose,
        CombatantSpatialState previousFirstState,
        CombatantSpatialState currentFirstState,
        CombatWeaponCollisionProfile secondProfile,
        CombatWeaponPose previousSecondPose,
        CombatWeaponPose currentSecondPose,
        CombatantSpatialState previousSecondState,
        CombatantSpatialState currentSecondState,
        decimal ticksPerSecond = 60m)
    {
        ArgumentNullException.ThrowIfNull(firstProfile);
        ArgumentNullException.ThrowIfNull(previousFirstPose);
        ArgumentNullException.ThrowIfNull(currentFirstPose);
        ArgumentNullException.ThrowIfNull(previousFirstState);
        ArgumentNullException.ThrowIfNull(currentFirstState);
        ArgumentNullException.ThrowIfNull(secondProfile);
        ArgumentNullException.ThrowIfNull(previousSecondPose);
        ArgumentNullException.ThrowIfNull(currentSecondPose);
        ArgumentNullException.ThrowIfNull(previousSecondState);
        ArgumentNullException.ThrowIfNull(currentSecondState);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);
        if (previousFirstState.CombatantId != currentFirstState.CombatantId ||
            previousSecondState.CombatantId != currentSecondState.CombatantId ||
            currentFirstState.CombatantId == currentSecondState.CombatantId)
            throw new ArgumentException("Weapon clash snapshots must identify two stable, distinct combatants.");

        var firstPrevious = firstProfile.ToWorldShapes(previousFirstPose, previousFirstState);
        var firstCurrent = firstProfile.ToWorldShapes(currentFirstPose, currentFirstState);
        var secondPrevious = secondProfile.ToWorldShapes(previousSecondPose, previousSecondState);
        var secondCurrent = secondProfile.ToWorldShapes(currentSecondPose, currentSecondState);
        EnsureStableTopology(firstProfile, firstPrevious, firstCurrent);
        EnsureStableTopology(secondProfile, secondPrevious, secondCurrent);

        var maximumDisplacementSquared = Math.Max(
            MaximumDisplacement(firstPrevious, firstCurrent),
            MaximumDisplacement(secondPrevious, secondCurrent));
        var threshold = Math.Min(firstProfile.SubstepThresholdMeters, secondProfile.SubstepThresholdMeters);
        var substeps = CalculateSubsteps(
            maximumDisplacementSquared,
            threshold,
            Math.Max(firstProfile.SubstepsPerTick, secondProfile.SubstepsPerTick));

        var contacts = new List<CombatWeaponClashContact>();
        for (var firstIndex = 0; firstIndex < firstPrevious.Count; firstIndex++)
        for (var secondIndex = 0; secondIndex < secondPrevious.Count; secondIndex++)
        {
            for (var step = 0; step <= substeps; step++)
            {
                var amount = (decimal)step / substeps;
                var firstShape = Interpolate(firstPrevious[firstIndex], firstCurrent[firstIndex], amount);
                var secondShape = Interpolate(secondPrevious[secondIndex], secondCurrent[secondIndex], amount);
                if (!CombatSpatialMap.MayOverlap(firstShape, secondShape) ||
                    !CombatGeometryQuery.Intersects(firstShape, secondShape))
                    continue;

                var manifold = CombatContactManifoldCalculator.Calculate(firstShape, secondShape);
                var firstLocalPoint = CombatContactManifoldCalculator.GetLocalCenterlinePoint(
                    firstProfile.Parts[firstIndex].Shape, manifold.FirstShapeParameter);
                var secondLocalPoint = CombatContactManifoldCalculator.GetLocalCenterlinePoint(
                    secondProfile.Parts[secondIndex].Shape, manifold.SecondShapeParameter);
                var firstPreviousPoint = previousFirstPose.ToWorldPose(previousFirstState).TransformPoint(firstLocalPoint);
                var firstCurrentPoint = currentFirstPose.ToWorldPose(currentFirstState).TransformPoint(firstLocalPoint);
                var secondPreviousPoint = previousSecondPose.ToWorldPose(previousSecondState).TransformPoint(secondLocalPoint);
                var secondCurrentPoint = currentSecondPose.ToWorldPose(currentSecondState).TransformPoint(secondLocalPoint);
                var firstVelocity = (firstCurrentPoint - firstPreviousPoint) * ticksPerSecond;
                var secondVelocity = (secondCurrentPoint - secondPreviousPoint) * ticksPerSecond;
                var kinematics = CombatContactKinematicsCalculator.Calculate(manifold, firstVelocity, secondVelocity);

                contacts.Add(new CombatWeaponClashContact(
                    firstProfile.Parts[firstIndex].Id,
                    secondProfile.Parts[secondIndex].Id,
                    manifold,
                    kinematics,
                    IsBlade(firstProfile.Parts[firstIndex])
                        ? ClassifyBladeContact(manifold.FirstShapeParameter)
                        : null,
                    IsBlade(secondProfile.Parts[secondIndex])
                        ? ClassifyBladeContact(manifold.SecondShapeParameter)
                        : null)
                {
                    TimeFraction = amount
                });
                break;
            }
        }
        return Array.AsReadOnly(contacts.ToArray());
    }

    // Keep every sampled endpoint movement within the configured spatial threshold.
    // The configured count is a minimum once subdivision is required; fast sweeps
    // increase it rather than silently stretching a fixed number of samples.
    private static int CalculateSubsteps(decimal maximumDisplacementSquared, decimal threshold, int minimumSubsteps)
    {
        var thresholdSquared = threshold * threshold;
        if (maximumDisplacementSquared <= thresholdSquared)
            return 1;

        var substeps = minimumSubsteps;
        while (maximumDisplacementSquared > thresholdSquared * substeps * substeps)
        {
            if (substeps == 256)
                throw new InvalidOperationException("Weapon sweep exceeds the supported per-tick subdivision limit.");
            substeps++;
        }

        return substeps;
    }

    private static bool IsBlade(CombatWeaponCollisionPart part) =>
        string.Equals(part.Id, "blade", StringComparison.Ordinal) && part.Shape is CombatLocalCapsule;

    private static void EnsureStableTopology(
        CombatWeaponCollisionProfile profile,
        IReadOnlyList<ICombatCollisionShape> previous,
        IReadOnlyList<ICombatCollisionShape> current)
    {
        if (previous.Count != current.Count || profile.Parts.Count != current.Count)
            throw new InvalidOperationException("Weapon collision topology cannot change during a logical tick.");
    }

    private static decimal MaximumDisplacement(
        IReadOnlyList<ICombatCollisionShape> previous,
        IReadOnlyList<ICombatCollisionShape> current)
    {
        var maximum = 0m;
        for (var index = 0; index < previous.Count; index++)
        {
            var first = previous[index];
            var second = current[index];
            var displacement = (first, second) switch
            {
                (CombatSphere a, CombatSphere b) => DistanceSquared(a.Center, b.Center),
                (CombatCapsule a, CombatCapsule b) => Math.Max(
                    DistanceSquared(a.Start, b.Start), DistanceSquared(a.End, b.End)),
                _ => throw new InvalidOperationException("Collision shape type cannot change during a tick.")
            };
            maximum = Math.Max(maximum, displacement);
        }
        return maximum;
    }

    private static ICombatCollisionShape Interpolate(
        ICombatCollisionShape previous,
        ICombatCollisionShape current,
        decimal amount) =>
        (previous, current) switch
        {
            (CombatSphere a, CombatSphere b) =>
                new CombatSphere(Lerp(a.Center, b.Center, amount), a.Radius),
            (CombatCapsule a, CombatCapsule b) =>
                new CombatCapsule(Lerp(a.Start, b.Start, amount), Lerp(a.End, b.End, amount), a.Radius),
            _ => throw new InvalidOperationException("Collision shape type cannot change during a logical tick.")
        };

    private static CombatVector3 Lerp(CombatVector3 from, CombatVector3 to, decimal amount) =>
        from + ((to - from) * amount);

    private static decimal DistanceSquared(CombatVector3 first, CombatVector3 second)
    {
        var delta = first - second;
        return (delta.X * delta.X) + (delta.Y * delta.Y) + (delta.Z * delta.Z);
    }
}
