using System;
using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class ScenarioBenchmarks
{
    private const string Formula = "if(revenue > 0, Math.Round((revenue - costs) / revenue * 100, 2), 0.0)";
    private readonly ExpressionContext _template = ContextBenchmarks.CreateTemplate();
    private IDynamicExpression _cached = null!;
    private double _revenue = 1250;
    private double _costs = 800;

    [GlobalSetup]
    public void Setup()
    {
        _cached = Compile(_template.Clone());
        if (!NativeMargin().Equals(Evaluate(_cached)))
        {
            throw new InvalidOperationException("The compiled margin differs from the native calculation.");
        }
    }

    // Reference cost of the same calculation with inputs already in C# fields.
    [Benchmark]
    public double NativeMargin() =>
        _revenue > 0 ? Math.Round((_revenue - _costs) / _revenue * 100, 2) : 0.0;

    // One-off formula including configuration, type resolution, compilation and first use.
    [Benchmark]
    public object FreshContext() => Evaluate(Compile(ContextBenchmarks.CreateTemplate()));

    // Cache miss with the imports and parser settings already available in a template.
    [Benchmark]
    public object ClonedTemplate() => Evaluate(Compile(_template.Clone()));

    // Cache hit with a value provider attached only for the duration of this call.
    [Benchmark]
    public object CachedExpression() => Evaluate(_cached);

    private static IDynamicExpression Compile(ExpressionContext context)
    {
        context.Variables.ResolveVariableType += ResolveType;
        try
        {
            return context.CompileDynamic(Formula);
        }
        finally
        {
            context.Variables.ResolveVariableType -= ResolveType;
        }
    }

    private object Evaluate(IDynamicExpression expression)
    {
        VariableCollection variables = expression.Context.Variables;
        variables.ResolveVariableValue += ResolveValue;
        try
        {
            return expression.Evaluate();
        }
        finally
        {
            variables.ResolveVariableValue -= ResolveValue;
        }
    }

    private static void ResolveType(object? sender, ResolveVariableTypeEventArgs e) => e.VariableType = typeof(double);

    private void ResolveValue(object? sender, ResolveVariableValueEventArgs e) =>
        e.VariableValue = e.VariableName == "revenue" ? _revenue : _costs;
}
