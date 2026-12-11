using System.Globalization;
using MythicalExodus.Headless.Combat;

if (args.Length != 2 ||
    string.IsNullOrWhiteSpace(args[0]) ||
    !decimal.TryParse(args[1], NumberStyles.Number, CultureInfo.InvariantCulture, out var ticksPerSecond) ||
    ticksPerSecond <= 0m)
{
    Console.Error.WriteLine("Usage: MythicalExodus.Headless <combat-save-file-path> <ticks-per-second>");
    return 2;
}

var runtime = new HeadlessCombatRuntime(args[0], ticksPerSecond);

Console.WriteLine("Mythical Exodus — headless combat host");
Console.WriteLine($"Logical tick restored: {runtime.Now.Tick}");
Console.WriteLine($"Active combatants: {runtime.ActiveCombatants.Count}");
Console.WriteLine($"Registered combatants: {runtime.AllCombatants.Count}");
Console.WriteLine("Combat temporal runtime initialized.");

return 0;
