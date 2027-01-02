using System.Globalization;
using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ErrorExamplesTests
{
    private record Row(string Expression, int? Boxes, string Compilation, string? Evaluation);

    [Test]
    public void ShippingRuleStages()
    {
        Row[] rows = JsonSerializer.Deserialize<Row[]>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "errors.json")), JsonSerializerOptions.Web)!;
        Assert.That(rows, Has.Length.GreaterThanOrEqualTo(7));
        foreach (Row row in rows)
        {
            if (row.Compilation != "Success")
            {
                ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => new ShippingRule(row.Expression));
                Assert.That(error!.Reason.ToString(), Is.EqualTo(row.Compilation), row.Expression);
                Assert.That(row.Evaluation, Is.Null);
                continue;
            }

            var rule = new ShippingRule(row.Expression);
            int boxes = row.Boxes ?? 0;
            if (row.Evaluation == nameof(DivideByZeroException))
            {
                Assert.Throws<DivideByZeroException>(() => rule.Evaluate(boxes));
            }
            else
            {
                Assert.That(rule.Evaluate(boxes).ToString(CultureInfo.InvariantCulture), Is.EqualTo(row.Evaluation));
            }
        }
    }

    [TestCase("12 /", "The formula contains invalid syntax.")]
    [TestCase("12 / unknown", "The formula references an unknown name.")]
    [TestCase("12 / 2.0", "The formula uses incompatible types.")]
    public void ClassifyRejectedRule(string formula, string expected)
    {
        var messages = new List<string>();
        Assert.That(Errors.Load(formula, messages.Add), Is.Null);
        Assert.That(messages, Is.EqualTo(new[] { expected }));
    }

    [TestCase("12 /", 4, 0)]
    [TestCase("12 / unknown", 5, 7)]
    public void HighlightRejectedRule(string formula, int offset, int length)
    {
        var selections = new List<(int, int)>();
        var messages = new List<string>();
        Errors.Check(formula, (start, count) => selections.Add((start, count)), messages.Add);
        Assert.That(selections, Is.EqualTo(new[] { (offset, length) }));
        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0], Is.Not.Empty);
    }

    [Test]
    public void FallbackMessage() =>
        Assert.That(Errors.Describe(CompileExceptionReason.ConstantOverflow),
            Is.EqualTo("The formula could not be compiled."));

    [Test]
    public void ReuseAfterFailureAndPreserveZero()
    {
        var messages = new List<string>();
        (int? failed, int? corrected) = Errors.Retry(messages.Add);
        Assert.That(failed, Is.Null);
        Assert.That(corrected, Is.EqualTo(4));
        ShippingRule? rule = Errors.Load("12 / boxes", messages.Add);
        Assert.That(Errors.Calculate(rule!, 13, messages.Add), Is.Zero);
        Assert.That(messages, Is.EqualTo(new[] { "Cannot divide by zero." }));
    }

    [Test]
    public void EvaluationExceptions()
    {
        var c = new ExpressionContext();
        c.Options.Checked = true;
        c.Variables["count"] = int.MaxValue;
        c.Variables["scores"] = new[] { 12, 18, 30 };
        IGenericExpression<int> addition = c.CompileGeneric<int>("count + 1");
        IGenericExpression<int> index = c.CompileGeneric<int>("scores[3]");
        Assert.Throws<OverflowException>(() => addition.Evaluate());
        Assert.Throws<IndexOutOfRangeException>(() => index.Evaluate());
        c.Imports.AddType(typeof(DiscountRules));
        IGenericExpression<decimal> discount = c.CompileGeneric<decimal>("Discount(-100m)");
        ArgumentOutOfRangeException? error = Assert.Throws<ArgumentOutOfRangeException>(() => discount.Evaluate());
        Assert.That(error!.ParamName, Is.EqualTo("amount"));
    }

    public sealed class FailingOwner
    {
        public InvalidOperationException Failure { get; } = new("Application failure");
        public int Read() => throw Failure;
        public int Value => throw Failure;
        public static int Imported(FailingOwner owner) => throw owner.Failure;
    }

    [TestCase("Read()")]
    [TestCase("Value")]
    [TestCase("item.Value")]
    [TestCase("app.Imported(item)")]
    public void OriginalExceptionReachesCaller(string formula)
    {
        var owner = new FailingOwner();
        var c = new ExpressionContext(owner);
        c.Variables["item"] = owner;
        c.Imports.AddType(typeof(FailingOwner), "app");
        IGenericExpression<int> expression = c.CompileGeneric<int>(formula);
        Assert.That(Assert.Throws<InvalidOperationException>(() => expression.Evaluate()), Is.SameAs(owner.Failure));
    }
}
