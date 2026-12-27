using System;
using System.Collections.Generic;
using Flee.PublicTypes;

namespace FormulaExamples;

public sealed record PricingRule(string Id, int Revision, string Formula);

// One sequential worker, one tenant, one fixed pricing profile.
public sealed class PricingEvaluator
{
    private const int Capacity = 64;
    private readonly Dictionary<string, Entry> cache = new();

    private sealed record Entry(PricingRule Rule, IGenericExpression<decimal> Expression);

    public decimal Evaluate(PricingRule rule, decimal amount)
    {
        var expression = GetOrCompile(rule);
        expression.Context.Variables["amount"] = amount;
        return expression.Evaluate();
    }

    internal IGenericExpression<decimal> GetOrCompile(PricingRule rule)
    {
        if (cache.TryGetValue(rule.Id, out var entry) && entry.Rule == rule)
        {
            return entry.Expression;
        }

        var context = Configuration.CreatePricingContext();
        var expression = context.CompileGeneric<decimal>(rule.Formula);

        // A failed compilation leaves the previous entry intact.
        if (entry is null && cache.Count >= Capacity)
        {
            cache.Clear();
        }

        cache[rule.Id] = new Entry(rule, expression);
        return expression;
    }
}
