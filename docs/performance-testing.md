# Performance and extreme-load testing

This suite separates correctness stress tests from machine-dependent benchmarks.

## Coverage

- **Spatial simulation:** 100, 1,000 and 10,000 registered combatants; per-tick state advancement and deterministic snapshots.
- **Collision geometry:** sphere/capsule intersection batches at 1, 8 and 32 shapes per side (up to 1,024 pair tests per benchmark invocation).
- **Persistence:** repeated SQLite logical-instant commits using the production save-store implementation.
- **Correctness under load:** xUnit stress scenarios exercise 100 combatants for 120 ticks, 1,000 for 60 ticks and 5,000 for 10 ticks, plus a 256 × 256 geometry batch.

## Running locally

Run correctness tests:

```bash
dotnet test MythicalExodus.sln --configuration Release
```

Run the benchmark suite non-interactively:

```bash
dotnet run --project benchmarks/MythicalExodus.Performance/MythicalExodus.Performance.csproj --configuration Release -- --filter '*' --job Short
```

BenchmarkDotNet reports elapsed time, throughput-derived measurements and managed allocations. Results are hardware/runtime dependent; compare runs on the same runner class and .NET version. The CI workflow retains raw BenchmarkDotNet reports as an artifact.

## Interpretation and limits

The current benchmark suite measures spatial tick advancement, spatial snapshots, primitive collision-query throughput and SQLite commit cost. It is not yet a full-world benchmark and does not claim to measure navigation, streaming, NPC decision-making, every combat scheduler branch, or a complete encounter with authored weapon sweeps. Those require separate representative workloads and should not be inferred from these microbenchmarks.

No hard millisecond threshold is asserted in unit tests: shared CI hardware is noisy. Correctness tests assert invariants, while BenchmarkDotNet captures timing and allocation data for comparison. Load levels are explicit test parameters, not claims about the maximum supported production population.
