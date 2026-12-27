using System.Globalization;
using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class InvoiceLineTests
{
    private record Rule(string Name, string Formula, decimal Amount);
    private record Tier(int Quantity, decimal UnitPrice, decimal Before, int Percent, decimal Amount);
    private record Literal(string Text, string Type);
    private record Midpoint(int Quantity, decimal UnitPrice, decimal Raw, decimal Even, decimal Away);
    private record Totals(decimal PerLine, decimal AtEnd);
    private record Recipe(Rule[] Rules, Tier[] Threshold, Literal[] Literals, Midpoint[] Rounding, Totals Invoice);
    private static readonly Recipe Data = JsonSerializer.Deserialize<Recipe>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "pricing.json")), JsonSerializerOptions.Web)!;
    private static string Formula => Data.Rules.Single(r => r.Name == "Quantity discount").Formula;

    [Test]
    public void SameInputsWithDifferentRules()
    {
        foreach (Rule row in Data.Rules)
        {
            Assert.That(new InvoiceLine(row.Formula).Calculate(10, 2m), Is.EqualTo(row.Amount), row.Name);
        }
    }

    [Test]
    public void ReuseOneRuleAcrossThresholdAndMidpoints()
    {
        var line = new InvoiceLine(Formula);
        foreach (Tier row in Data.Threshold)
        {
            Assert.That(row.Quantity * row.UnitPrice, Is.EqualTo(row.Before));
            Assert.That(row.Before * (1m - row.Percent / 100m), Is.EqualTo(row.Amount));
            Assert.That(line.Calculate(row.Quantity, row.UnitPrice), Is.EqualTo(row.Amount));
        }
        foreach (Midpoint row in Data.Rounding)
        {
            decimal raw = line.CalculateUnrounded(row.Quantity, row.UnitPrice);
            Assert.That(raw, Is.EqualTo(row.Raw));
            Assert.That(line.Calculate(row.Quantity, row.UnitPrice), Is.EqualTo(row.Even));
            Assert.That(Math.Round(raw, 2, MidpointRounding.AwayFromZero), Is.EqualTo(row.Away));
        }
    }

    [Test]
    public void RoundingStageChangesInvoiceTotal()
    {
        var line = new InvoiceLine(Formula);
        decimal rounded = 0m, raw = 0m;
        for (int i = 0; i < 2; i++)
        {
            rounded += line.Calculate(10, 2.345m);
            raw += line.CalculateUnrounded(10, 2.345m);
        }
        Assert.That(rounded, Is.EqualTo(Data.Invoice.PerLine));
        Assert.That(Math.Round(raw, 2, MidpointRounding.ToEven), Is.EqualTo(Data.Invoice.AtEnd));
    }

    [Test]
    public void DecimalFactorsKeepTheResultDecimal()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        foreach (Literal literal in Data.Literals)
        {
            Assert.That(context.CompileDynamic(literal.Text).Evaluate().GetType().Name, Is.EqualTo(literal.Type));
        }

        context.Variables["quantity"] = 10;
        context.Variables["unitPrice"] = 2m;
        Assert.That(context.CompileDynamic(Formula).Evaluate(), Is.TypeOf<decimal>());
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() =>
            new InvoiceLine(Formula.Replace("0.9m, 1m", "0.9, 1")));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
    }

    [Test]
    public void QuantityPolicyIsSeparateFromNumericLimits()
    {
        var line = new InvoiceLine(Formula);
        Assert.That(line.Calculate(0, 2m), Is.Zero);
        Assert.That(line.Calculate(-1, 2m), Is.EqualTo(-2m));
        Assert.Throws<OverflowException>(() => line.Calculate(10, decimal.MaxValue));
    }
}
