using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class TrustExamplesTests
{
    [Test]
    public void ShippingUsesValidatedInputs()
    {
        var quote = new ShippingQuote();
        Assert.That(quote.Calculate(2m), Is.EqualTo(5.50m));
        foreach (decimal invalid in new[] { -5m, 0m, 30.01m })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => quote.Calculate(invalid));
        }

        Assert.Throws<InvalidOperationException>(() => quote.Calculate(30m));
        Assert.That(quote.Calculate(29.6m), Is.EqualTo(40m));
    }

    [TestCase(true, 90)]
    [TestCase(false, 100)]
    public void DedicatedPricingInput(bool preferred, int expected)
    {
        var order = new PricingInput(100m, 2, preferred);
        Assert.That(TrustExamples.Price(order), Is.EqualTo((decimal)expected));
    }

    [Test]
    public void OnlyTheSelectedPricingMethodIsImported()
    {
        ExpressionContext c = TrustExamples.SelectDiscount();
        Assert.That(c.CompileGeneric<decimal>("pricing.Discount(1200m)").Evaluate(), Is.EqualTo(120m));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic("pricing.Shipping(1200m)"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [TestCase("3.00m + weight * 1.25m")]
    [TestCase("shipping.Quote(weight)")]
    public void VariableNamesDoNotDescribeMethodCalls(string formula)
    {
        IGenericExpression<decimal> expression = TrustExamples.Inspect(formula);
        Assert.That(expression.Info.GetReferencedVariables(), Is.EqualTo(new[] { "weight" }));
        Assert.That(expression.Evaluate(), Is.EqualTo(5.50m));
    }
}
