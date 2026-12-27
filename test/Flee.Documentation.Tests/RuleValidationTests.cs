using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class RuleValidationTests
{
    private record Candidate(string Id, string Formula);
    private record Check(string Formula, string Reason);
    private record Order(int Stock, int Requested, bool Expected, Dictionary<string, string> Results);
    private record Recipe(Candidate[] Candidates, Check[] Checks, Order[] Orders);
    private static readonly Recipe Data = JsonSerializer.Deserialize<Recipe>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "validation.json")), JsonSerializerOptions.Web)!;
    private static readonly RuleExample[] Examples = Data.Orders
        .Select(row => new RuleExample(row.Stock, row.Requested, row.Expected)).ToArray();

    [Test]
    public void CompilationChecks()
    {
        foreach (Check row in Data.Checks)
        {
            if (row.Reason == "Success")
            {
                IGenericExpression<bool> rule = RuleValidation.Compile(row.Formula);
                Assert.Throws<InvalidOperationException>(() => RuleValidation.Validate(rule, Examples));
                continue;
            }

            ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => RuleValidation.Compile(row.Formula));
            Assert.That(error!.Reason.ToString(), Is.EqualTo(row.Reason));
        }
    }

    [Test]
    public void CompareEveryOrderEvenAfterAnEvaluationFailure()
    {
        foreach (Candidate candidate in Data.Candidates)
        {
            IGenericExpression<bool> rule = RuleValidation.Compile(candidate.Formula);
            foreach (Order order in Data.Orders)
            {
                string expected = order.Results[candidate.Id];
                bool Evaluate() => RuleValidation.Evaluate(rule, order.Stock, order.Requested);
                if (expected == nameof(DivideByZeroException))
                {
                    Assert.Throws<DivideByZeroException>(() => Evaluate());
                }
                else
                {
                    Assert.That(Evaluate(), Is.EqualTo(bool.Parse(expected)), $"{candidate.Id}, {order}");
                }
            }
        }
    }

    [Test]
    public void ActivateOnlyAfterAllChecksPass()
    {
        IGenericExpression<bool> original = RuleValidation.Compile("requested > 0 and stock > requested");
        IGenericExpression<bool> active = original;
        void Activate(string text)
        {
            IGenericExpression<bool> candidate = RuleValidation.Compile(text);
            RuleValidation.Validate(candidate, Examples);
            active = candidate;
        }
        string Formula(string id) => Data.Candidates.Single(row => row.Id == id).Formula;

        Assert.That(RuleValidation.Evaluate(active, 5, 5), Is.False);
        Assert.Throws<ExpressionCompileException>(() => Activate("stock +"));
        Assert.Throws<InvalidOperationException>(() => Activate(Formula("A")));
        Assert.Throws<InvalidOperationException>(() => Activate(Formula("B")));
        Assert.Throws<DivideByZeroException>(() => Activate(Formula("C")));
        Assert.That(active, Is.SameAs(original));
        Assert.That(active.Evaluate(), Is.False);
        Assert.That(active.Context.Variables["requested"], Is.EqualTo(5));

        Activate(Formula("D"));
        Assert.That(active, Is.Not.SameAs(original));
        Assert.That(RuleValidation.Evaluate(active, 8, 8), Is.True);
        Assert.Throws<ArgumentException>(() => RuleValidation.Validate(active, []));
    }
}
