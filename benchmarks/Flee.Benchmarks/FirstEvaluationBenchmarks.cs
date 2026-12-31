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

    // The literal is the control. Reading the virtual property also looks up the bag variable.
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

    // Compile outside the timed region. Keep the single invocation per iteration
    // selected by IterationSetup so no generated method is evaluated twice.
    [IterationSetup(Target = nameof(FirstEvaluation))]
    public void CompileBatch()
    {
        for (int i = 0; i < _fresh.Length; i++)
        {
            _fresh[i] = Compile();
        }
    }

    // Measure parsing, binding and IL generation without invoking the generated method.
    [Benchmark]
    public IGenericExpression<int> Compile() => _context.CompileGeneric<int>(Formula);

    // Each method runs for the first time in a warmed-up process, including any JIT work.
    // Batching extends the timed interval. OperationsPerInvoke reports time per expression.
    // Check MinIterationTime warnings and variation before interpreting small differences.
    // To probe tiered PGO, repeat the same .NET 10 job with DOTNET_TieredPGO=0.
    // This affects the entire process, so it cannot isolate an individual helper.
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

    // Include both compilation and first use for a one-off expression.
    [Benchmark]
    public int CompileAndEvaluate() => Compile().Evaluate();

    // Setup has already evaluated this expression once.
    [Benchmark]
    public int CachedEvaluation() => _cached.Evaluate();
}
