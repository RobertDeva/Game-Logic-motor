namespace MythicalExodus.Domain.Progression;
public sealed class ProgressionCostCalculator
{
    public const int MinimumTargetLevel = 2;
    public const int MaximumTargetLevel = 753;
    private const decimal ApprovedCostMultiplier = 0.90m;

    public long GetOriginalCostForTargetLevel(int targetLevel)
    {
        ValidateTargetLevel(targetLevel);
        return targetLevel switch
        {
            2 => 673, 3 => 689, 4 => 706, 5 => 723, 6 => 740,
            7 => 757, 8 => 775, 9 => 793, 10 => 811, 11 => 829, 12 => 847,
            _ => CalculatePolynomialCost(targetLevel)
        };
    }

    public long GetCostForTargetLevel(int targetLevel)
    {
        var originalCost = GetOriginalCostForTargetLevel(targetLevel);
        return decimal.ToInt64(decimal.Round(originalCost * ApprovedCostMultiplier, 0, MidpointRounding.AwayFromZero));
    }

    public long GetCumulativeCostThroughLevel(int targetLevel)
    {
        ValidateTargetLevel(targetLevel);
        long total = 0;
        for (var level = MinimumTargetLevel; level <= targetLevel; level++)
            total = checked(total + GetCostForTargetLevel(level));
        return total;
    }

    private static long CalculatePolynomialCost(int targetLevel)
    {
        var level = (decimal)targetLevel;
        var originalCost = 0.02m * level * level * level + 3.06m * level * level + 105.6m * level - 895m;
        return decimal.ToInt64(decimal.Round(originalCost, 0, MidpointRounding.AwayFromZero));
    }

    private static void ValidateTargetLevel(int targetLevel)
    {
        if (targetLevel is < MinimumTargetLevel or > MaximumTargetLevel)
            throw new ArgumentOutOfRangeException(nameof(targetLevel), targetLevel,
                $"Target level must be between {MinimumTargetLevel} and {MaximumTargetLevel}.");
    }
}
