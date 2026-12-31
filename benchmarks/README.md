# Flee benchmarks

Run from the repository root in Release mode, outside the debugger.

```sh
dotnet run -c Release -f net10.0 --project benchmarks/Flee.Benchmarks -- --filter "*.EvaluationBenchmarks.*" --job Short
```

Use `--list flat` to discover cases or `--filter "*"` to run all groups.
Compilation, evaluation, context cloning and variable access are measured separately.
`ScenarioBenchmarks` compares a margin calculation with fresh, cloned and cached state.
Benchmarks are opt-in and run outside NUnit and release validation.

Use `net48` on Windows for .NET Framework. With SDK 11, `net11.0` runs in-process
because BenchmarkDotNet 0.15.8 cannot launch isolated .NET 11 jobs.

## First evaluation

```sh
dotnet run -c Release -f net10.0 --project benchmarks/Flee.Benchmarks -- --filter "*FirstEvaluationBenchmarks.*" "*CalculationEngineBenchmarks.*" --job Short
```

`FirstEvaluationBenchmarks` compares a literal, a stored variable, an on-demand
function and a virtual property on a stored object. Each formula returns 11.
The virtual property case includes the variable lookup.

| Method | Timed work |
| --- | --- |
| `Compile` | Parse, bind and emit a fresh expression. |
| `FirstEvaluation` | Invoke each newly generated method once, including any first-call JIT work. |
| `CompileAndEvaluate` | Compile and immediately evaluate one expression. |
| `CachedEvaluation` | Reuse an expression already evaluated during setup. |

First use refers to each generated method in a warmed-up process. For
`FirstEvaluation`, iteration setup compiles 256 independent expressions outside
the timed region. Keep the single invocation per iteration selected by
BenchmarkDotNet. The reported time is per expression. Check variation and
`MinIterationTime` warnings even for optimized lookups. Repeat short runs
before interpreting small differences.

`CalculationEngineBenchmarks.LoadChain` measures creating an engine and adding
100 dependent expressions. Each addition includes compilation and initial
evaluation. `RecalculateChain` measures a full recalculation of the previously
loaded engine. Both report time per chain.

To check sensitivity to tiered PGO, repeat the .NET 10 run in a separate
process with `DOTNET_TieredPGO=0`. Keep the job and process mode unchanged.
This changes JIT behavior throughout the process and cannot isolate a single
helper method.

## Compare revisions

1. Run the same benchmarks on each revision with the same machine, runtime, job
   and process mode. Keep the machine idle and the benchmark code unchanged.
2. Append `--artifacts .scratch/benchmarks/before --exporters json` on the first
   run and change `before` to `after` on the second.
3. Compare matching rows in each `results/*-report-github.md`. Check the mean,
   variation and managed bytes allocated per operation. Repeat without `--job Short`
   before drawing conclusions about small differences.
