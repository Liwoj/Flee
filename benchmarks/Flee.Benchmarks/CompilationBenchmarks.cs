using System;
using System.Collections.Generic;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;
using Flee.Shared;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class CompilationBenchmarks
{
    private readonly ExpressionContext _context = new();
    private readonly ExpressionContext _resolved = new();

    [GlobalSetup]
    public void Setup()
    {
        _context.Options.ParseCulture = CultureInfo.InvariantCulture;
        _context.Imports.AddType(typeof(Math), "Math");
        VariableCollection variables = _context.Variables;
        variables["a"] = 2;
        variables["b"] = 4;
        variables["c"] = 3;
        variables["flag"] = true;
        variables["price"] = 12.5m;
        variables["quantity"] = 3m;
        variables["x"] = 2.5;
        variables["n"] = 3;
        variables["name"] = "Example";
        variables["codes"] = new List<int> { 1, 2, 3 };

        // Preserve the original compilation workloads' on-demand variable binding.
        _resolved.Options.ParseCulture = CultureInfo.InvariantCulture;
        _resolved.Variables.ResolveVariableType += (_, e) => e.VariableType = typeof(int);
    }

    // Minimal parse and IL generation without any variable lookup.
    [Benchmark]
    public IDynamicExpression Constant() => _context.CompileDynamic("1");

    // Built-in integer addition emits a single arithmetic operation.
    [Benchmark]
    public IDynamicExpression IntegerSum() => _context.CompileDynamic("a + b");

    // Decimal arithmetic binds an overloaded operator.
    [Benchmark]
    public IDynamicExpression DecimalProduct() => _context.CompileDynamic("price * quantity");

    // A small positive integer literal lets Flee emit repeated multiplication.
    [Benchmark]
    public IDynamicExpression LiteralPower() => _context.CompileDynamic("x ^ 3");

    // The same exponent supplied at runtime requires a Math.Pow call.
    [Benchmark]
    public IDynamicExpression VariablePower() => _context.CompileDynamic("x ^ n");

    // Bind a static method from an imported type with many numeric overloads.
    [Benchmark]
    public IDynamicExpression ImportedMethod() => _context.CompileDynamic("Math.Max(a, b)");

    // Resolve the second instance method against the first call's return type.
    [Benchmark]
    public IDynamicExpression ChainedMethods() => _context.CompileDynamic("name.Substring(0, 3).ToUpper()");

    // Inline IN lists expand to comparisons and conditional jumps.
    [Benchmark]
    public IDynamicExpression InlineMembership() => _context.CompileDynamic("a IN (1, 2, 3)");

    // Collection membership binds a Contains call instead.
    [Benchmark]
    public IDynamicExpression CollectionMembership() => _context.CompileDynamic("a IN codes");

    // Nested AND/OR requires short-circuit targets at different depths.
    [Benchmark]
    public IDynamicExpression ShortCircuit() => _context.CompileDynamic("a > 0 AND (b < 10 OR c = 5)");

    // With ten integer operands the jump over the true arm fits in a short branch.
    [Benchmark]
    public IDynamicExpression ShortBranch() => _context.CompileDynamic(CompilationExpressions.ShortBranch);

    // One more operand currently forces a second IL emission pass for a long jump.
    [Benchmark]
    public IDynamicExpression LongBranch() => _context.CompileDynamic(CompilationExpressions.LongBranch);

    // Original small workload mixing real powers, integer division and resolved variables.
    [Benchmark]
    public IDynamicExpression SmallFormula() => _resolved.CompileDynamic(CompilationExpressions.Small);

    // Stress the parser and branch layout with 414 membership checks and 30 variables.
    [Benchmark]
    public IDynamicExpression LargeFormula() => _resolved.CompileDynamic(CompilationExpressions.Large);
}
