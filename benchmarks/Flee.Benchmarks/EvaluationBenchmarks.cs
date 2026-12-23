using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class EvaluationBenchmarks
{
    private IGenericExpression<int> _typed = null!;
    private IDynamicExpression _dynamic = null!;
    private IDynamicExpression _resolved = null!;

    [GlobalSetup]
    public void Setup()
    {
        var context = new ExpressionContext();
        context.Variables["a"] = 200;
        context.Variables["b"] = 300;
        _typed = context.CompileGeneric<int>("a + b");
        _dynamic = context.CompileDynamic("a + b");

        var resolved = new ExpressionContext();
        resolved.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
        resolved.Variables.ResolveVariableValue += (_, e) => e.VariableValue = e.VariableName == "a" ? 200 : 300;
        _resolved = resolved.CompileDynamic("a + b");
    }

    // Read stored variables and return the sum without boxing the result.
    [Benchmark]
    public int TypedSum() => _typed.Evaluate();

    // Keep the inputs identical and include the dynamic API's boxed return value.
    [Benchmark]
    public object DynamicSum() => _dynamic.Evaluate();

    // Supply each value through an already attached handler on every evaluation.
    [Benchmark]
    public object ResolvedSum() => _resolved.Evaluate();
}
