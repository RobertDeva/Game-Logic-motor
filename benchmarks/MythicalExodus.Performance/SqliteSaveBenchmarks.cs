using BenchmarkDotNet.Attributes;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Performance;

[MemoryDiagnoser]
public class SqliteSaveBenchmarks
{
    private SqliteCombatTemporalStateStore _store = null!;
    private long _tick;

    [GlobalSetup]
    public void Setup()
    {
        var directory = Path.Combine(Path.GetTempPath(), "MythicalExodus-Benchmarks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        _store = new SqliteCombatTemporalStateStore(Path.Combine(directory, "benchmark.sqlite3"), "performance");
        _store.ConfigureTickRate(60m);
        _tick = 0;
    }

    [Benchmark]
    public void CommitOneLogicalInstant() =>
        _store.SetCurrentInstant(new SimulationInstant(++_tick));
}
