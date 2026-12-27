using BenchmarkDotNet.Running;
using WorldDominion.Benchmarks;

BenchmarkSwitcher.FromTypes([typeof(MapBenchmarks), typeof(StorageBenchmarks), typeof(SimulationBenchmarks), typeof(WarBenchmarks)]).Run(args);
