using System;
using BenchmarkDotNet.Attributes;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

namespace Flee.Benchmarks;

[MemoryDiagnoser]
public class CalculationEngineBenchmarks
{
    private readonly ExpressionContext _context = new();
    private readonly string[] _names = new string[100];
    private readonly string[] _formulas = new string[100];
    private CalculationEngine _engine = null!;

    [GlobalSetup]
    public void Setup()
    {
        _context.Variables["x"] = 5;
        for (int i = 0; i < _names.Length; i++)
        {
            _names[i] = $"a{i}";
            _formulas[i] = i == 0 ? "x" : $"a{i - 1} + x";
        }

        _engine = LoadChain();
        if (_engine.GetResult<int>(_names[_names.Length - 1]) != 500)
        {
            throw new InvalidOperationException("Unexpected calculation engine result.");
        }
    }

    // Reuse the loaded engine. Each operation recalculates the entire chain.
    [Benchmark]
    public void RecalculateChain() => _engine.Recalculate();

    // Time engine creation and loading the entire chain. Add compiles and immediately evaluates each atom.
    [Benchmark]
    public CalculationEngine LoadChain()
    {
        var engine = new CalculationEngine();
        for (int i = 0; i < _names.Length; i++)
        {
            engine.Add(_names[i], _formulas[i], _context);
        }

        return engine;
    }
}
