using System.Text.Json;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class LongswordMotionAssetTests
{
    [Fact]
    public void Motion_asset_covers_every_catalogue_action_with_exact_tick_samples()
    {
        using var catalogue = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json")));
        using var motion = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts", "longsword.motion.v1.json")));

        var movements = catalogue.RootElement.GetProperty("art").GetProperty("movements")
            .EnumerateArray().ToDictionary(
                movement => movement.GetProperty("id").GetString()!,
                movement => movement.GetProperty("durationMilliseconds").GetInt32(),
                StringComparer.Ordinal);
        var tracks = motion.RootElement.GetProperty("tracks").EnumerateArray().ToArray();

        Assert.Equal(movements.Count, tracks.Length);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            var actionId = track.GetProperty("actionId").GetString()!;
            Assert.True(seen.Add(actionId), $"Duplicate motion track for {actionId}.");
            Assert.True(movements.TryGetValue(actionId, out var durationMilliseconds),
                $"Motion track {actionId} has no catalogue action.");

            var expectedTicks = (int)Math.Round(durationMilliseconds * 60d / 1000d);
            Assert.Equal(expectedTicks, track.GetProperty("durationTicks").GetInt32());
            var frames = track.GetProperty("keyframes").EnumerateArray().ToArray();
            Assert.Equal(expectedTicks + 1, frames.Length);

            for (var tick = 0; tick < frames.Length; tick++)
            {
                var frame = frames[tick];
                Assert.Equal(tick, frame.GetProperty("tick").GetInt32());
                var origin = ReadVector(frame, "origin");
                var right = ReadVector(frame, "right");
                var up = ReadVector(frame, "up");
                var forward = ReadVector(frame, "forward");
                var edge = ReadVector(frame, "edgeDirection");
                var point = ReadVector(frame, "pointAxis");

                Assert.All(origin.Concat(right).Concat(up).Concat(forward).Concat(edge).Concat(point),
                    value => Assert.True(double.IsFinite(value)));

                AssertNear(1d, Length(right));
                AssertNear(1d, Length(up));
                AssertNear(1d, Length(forward));
                AssertNear(0d, Dot(right, up));
                AssertNear(0d, Dot(right, forward));
                AssertNear(0d, Dot(up, forward));
                AssertNear(1d, Dot(Cross(right, up), forward));
                AssertNear(1d, Length(edge));
                AssertNear(1d, Length(point));
            }
        }

        Assert.Equal(movements.Keys.Order(StringComparer.Ordinal), seen.Order(StringComparer.Ordinal));
    }

    private static double[] ReadVector(JsonElement frame, string name) =>
        frame.GetProperty(name).EnumerateArray().Select(value => value.GetDouble()).ToArray();

    private static double Length(double[] value) => Math.Sqrt(Dot(value, value));
    private static double Dot(double[] first, double[] second) =>
        first.Zip(second, (a, b) => a * b).Sum();

    private static double[] Cross(double[] first, double[] second) =>
    [
        first[1] * second[2] - first[2] * second[1],
        first[2] * second[0] - first[0] * second[2],
        first[0] * second[1] - first[1] * second[0]
    ];

    private static void AssertNear(double expected, double actual) =>
        Assert.InRange(Math.Abs(expected - actual), 0d, 0.0001d);
}