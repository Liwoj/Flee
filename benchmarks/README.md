# Flee benchmarks

Run from the repository root in Release mode, outside the debugger.

```sh
dotnet run -c Release -f net10.0 --project benchmarks/Flee.Benchmarks -- --filter "*.EvaluationBenchmarks.*" --job Short
```

Use `--list flat` to discover cases or `--filter "*"` to run all groups.
Benchmarks are opt-in and run outside NUnit and release validation.

Use `net48` on Windows for .NET Framework. With SDK 11, `net11.0` runs in-process
because BenchmarkDotNet 0.15.8 cannot launch isolated .NET 11 jobs.

## Benchmark groups

| Class | Measures |
| --- | --- |
| [CompilationBenchmarks](Flee.Benchmarks/CompilationBenchmarks.cs) | Compilation of simple and complex formulas |
| [FirstEvaluationBenchmarks](Flee.Benchmarks/FirstEvaluationBenchmarks.cs) | Compilation, first use and cached evaluation of the same formulas |
| [EvaluationBenchmarks](Flee.Benchmarks/EvaluationBenchmarks.cs) | Typed and dynamic evaluation with stored or on-demand variables |
| [CalculationEngineBenchmarks](Flee.Benchmarks/CalculationEngineBenchmarks.cs) | Loading and recalculating a chain of dependent expressions |
| [ContextBenchmarks](Flee.Benchmarks/ContextBenchmarks.cs) | Creating contexts and cloning contexts or expressions |
| [VariableBenchmarks](Flee.Benchmarks/VariableBenchmarks.cs) | Variable reads, updates and evaluation after updates |
| [ScenarioBenchmarks](Flee.Benchmarks/ScenarioBenchmarks.cs) | Margin calculation with fresh, cloned or cached state |

## Compare revisions

1. Run the same benchmarks on each revision with the same machine, runtime, job
   and process mode. Keep the machine idle and the benchmark code unchanged.
2. Append `--artifacts .scratch/benchmarks/before --exporters json` on the first
   run and change `before` to `after` on the second.
3. Compare matching rows in each `results/*-report-github.md`. Check the mean,
   variation and managed bytes allocated per operation. Repeat without `--job Short`
   before drawing conclusions about small differences.
