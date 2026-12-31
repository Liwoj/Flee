using System;
using BenchmarkDotNet.Attributes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class FirstEvaluationBenchmarks
{
    private const int BatchSize = 256;
    private readonly ExpressionContext _context = new();
    private readonly IGenericExpression<int>[] _fresh = new IGenericExpression<int>[BatchSize];
    private IGenericExpression<int> _cached = null!;

    [Params("5 * 2 + 1", "x * 2 + 1", "fn() * 2 + 1", "bag.Value * 2 + 1")]
    public string Formula { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _context.Variables["x"] = 5;
        if (Formula.StartsWith("bag.", StringComparison.Ordinal))
        {
            _context.Variables["bag"] = new PropertyBag();
        }
        _context.Variables.ResolveFunction += (_, e) => e.ReturnType = typeof(int);
        _context.Variables.InvokeFunction += (_, e) => e.Result = 5;
        _cached = Compile();
        if (_cached.Evaluate() != 11)
        {
            throw new InvalidOperationException("Unexpected expression result.");
        }
    }

    // Iteration setup forces a single invocation per iteration. Batch independent
    // methods so that every timed call includes its own first use, even after warmup.
    [IterationSetup(Target = nameof(FirstEvaluation))]
    public void CompileBatch()
    {
        for (int i = 0; i < _fresh.Length; i++)
        {
            _fresh[i] = Compile();
        }
    }

    [Benchmark]
    public IGenericExpression<int> Compile() => _context.CompileGeneric<int>(Formula);

    [Benchmark(OperationsPerInvoke = BatchSize)]
    public int FirstEvaluation()
    {
        int sum = 0;
        foreach (IGenericExpression<int> expression in _fresh)
        {
            sum += expression.Evaluate();
        }

        return sum;
    }

    [Benchmark]
    public int CompileAndEvaluate() => Compile().Evaluate();

    [Benchmark]
    public int CachedEvaluation() => _cached.Evaluate();
}
