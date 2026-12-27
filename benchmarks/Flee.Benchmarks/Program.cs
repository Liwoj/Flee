#if NET11_0
using System;
#endif
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

#if NET11_0
// BenchmarkDotNet 0.15.8 cannot generate an isolated .NET 11 job.
Console.WriteLine("Running in-process on .NET 11. Compare only with other in-process runs.");
if (!Array.Exists(args, arg => arg is "--inProcess" or "-i"))
{
    args = [.. args, "--inProcess"];
}
#endif

ManualConfig config = DefaultConfig.Instance.WithArtifactsPath(".scratch/benchmarks");
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
