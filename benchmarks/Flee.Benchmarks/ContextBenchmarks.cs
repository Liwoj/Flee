using System;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class ContextBenchmarks
{
    private readonly ExpressionContext _empty = new();
    private readonly ExpressionContext _template = CreateTemplate();
    private readonly ExpressionContext _ten = CreateTemplate();
    private readonly ExpressionContext _hundred = CreateTemplate();
    private IDynamicExpression _expression = null!;

    [GlobalSetup]
    public void Setup()
    {
        for (int i = 0; i < 100; i++)
        {
            if (i < 10)
            {
                _ten.Variables["v" + i] = i;
            }

            _hundred.Variables["v" + i] = i;
        }

        _expression = _ten.CompileDynamic("v0 + v1");
    }

    // Measure the fixed cost of initializing a new context.
    [Benchmark]
    public ExpressionContext CreateEmpty() => new();

    // Include configuring the parser and importing a type for each new formula.
    [Benchmark]
    public ExpressionContext CreateConfigured() => CreateTemplate();

    // Isolate the fixed cost of copying options and an empty collection.
    [Benchmark]
    public ExpressionContext CloneEmpty() => _empty.Clone();

    // Compare reusing configured imports with setting them up from scratch.
    [Benchmark]
    public ExpressionContext CloneConfigured() => _template.Clone();

    // Include copying a small set of typed variables.
    [Benchmark]
    public ExpressionContext CloneTenVariables() => _ten.Clone();

    // Increase only the number of variables to expose changes in copy cost.
    [Benchmark]
    public ExpressionContext CloneHundredVariables() => _hundred.Clone();

    // A compiled expression shares its evaluator while copying its ten-variable context.
    [Benchmark]
    public IExpression CloneExpression() => _expression.Clone();

    internal static ExpressionContext CreateTemplate()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Options.Checked = true;
        context.Imports.AddType(typeof(Math), "Math");
        return context;
    }
}
