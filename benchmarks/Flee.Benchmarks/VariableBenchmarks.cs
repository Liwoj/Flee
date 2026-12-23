using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class VariableBenchmarks
{
    private VariableCollection _variables = null!;
    private IDynamicExpression _sum = null!;

    [GlobalSetup]
    public void Setup()
    {
        var context = new ExpressionContext();
        _variables = context.Variables;
        _variables.DefineVariable("a", typeof(int));
        _variables.DefineVariable("b", typeof(int));
        _sum = context.CompileDynamic("a + b");
        UpdatePair();
    }

    // The public indexer returns a stored integer as an object.
    [Benchmark]
    public object Read() => _variables["a"];

    // Isolate the two indexer writes, including boxing the incoming integers.
    [Benchmark]
    public void UpdatePair()
    {
        _variables["a"] = 200;
        _variables["b"] = 300;
    }

    // Retain the original update-and-evaluate workload for comparison with writes alone.
    [Benchmark]
    public object UpdateAndEvaluate()
    {
        UpdatePair();
        return _sum.Evaluate();
    }
}
