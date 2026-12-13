# Preliminary performance baseline — 2026-12-13

This is the first automated BenchmarkDotNet baseline for the headless Mythical Exodus runtime. It was measured in GitHub Actions on an Intel Xeon Platinum 8573C runner (reported as 1 CPU, 4 logical / 2 physical cores), Ubuntu 26.04.1 LTS, .NET 8.0.34, BenchmarkDotNet 0.14.0.

The job used BenchmarkDotNet ShortRun: one launch, three warmups and three measured iterations. These figures are useful as an initial reference, not as statistically strong release guarantees. Compare future runs on the same runner class and runtime.

## Results

| Workload | Parameter | Mean | Allocated |
|---|---:|---:|---:|
| Spatial AdvanceOneTick | 100 combatants | 11.880 μs | 15.84 KB |
| Spatial Snapshot | 100 combatants | 7.860 μs | 11.59 KB |
| Spatial AdvanceOneTick | 1,000 combatants | 131.992 μs | 156.47 KB |
| Spatial Snapshot | 1,000 combatants | 139.260 μs | 113.55 KB |
| Spatial AdvanceOneTick | 10,000 combatants | 1,666.819 μs | 1,562.78 KB |
| Spatial Snapshot | 10,000 combatants | 2,515.903 μs | 1,133.08 KB |
| Geometry intersection batch | 1 × 1 shape pair | 292.3 ns | 0 B |
| Geometry intersection batch | 8 × 8 shape pairs | 16.413 μs | 0 B |
| Geometry intersection batch | 32 × 32 shape pairs | 256.772 μs | 0 B |
| SQLite logical-instant commit | one commit | 207.1 μs | 5.73 KB |

## Findings

1. Spatial work scales with active population. At 10,000 registered combatants, one spatial tick took about 1.67 ms and one sorted snapshot about 2.52 ms on this runner.
2. Managed allocation is the first optimization target. At 10,000 combatants, the spatial tick allocated about 1.53 MiB and the snapshot about 1.11 MiB. If both operations occur every 60 Hz tick, their measured means add to roughly 4.18 ms and 2.63 MiB per tick (about 158 MiB/s). This is an arithmetic projection from two separate microbenchmarks, not a measured combined runtime frame.
3. Primitive geometry queries were allocation-free in these workloads. The 32 × 32 batch evaluated 1,024 sphere/capsule pairs in about 0.257 ms.
4. SQLite commit cost was around 0.21 ms per logical-instant update in this microbenchmark. This does not include a populated save with many combatants, concurrent readers/writers, or storage hardware diversity.

## Next optimization and test targets

- Profile and reduce per-combatant allocations in CombatSpatialSimulation.AdvanceOneTick.
- Profile Snapshot ordering and string-based identity ordering; preserve deterministic ordering while reducing temporary allocations.
- Add combined tick-plus-snapshot benchmarks to measure a representative spatial frame rather than summing independent microbenchmarks.
- Add representative scheduler, weapon-sweep, contact-manifold, impact-resolution and populated SQLite-save workloads.
- Run longer benchmark jobs on a stable self-hosted or otherwise consistent runner before setting performance budgets.

No production behavior or simulation rules were changed to obtain these measurements.
