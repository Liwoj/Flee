using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class DispatchRuleTests
{
    private record Row(string Zone, int WeightKg, bool Accepted, int ExpectedCalls);
    private record Recipe(string Formula, Row[] Examples);
    private static readonly Recipe Data = JsonSerializer.Deserialize<Recipe>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dispatch.json")), JsonSerializerOptions.Web)!;

    public static class CountingCarrier
    {
        [ThreadStatic] public static int Calls;

        public static bool Serves(string zone)
        {
            Calls++;
            return DispatchRule.Carrier.Serves(zone);
        }
    }

    [Test]
    public void ReuseRuleAcrossParcels()
    {
        var rule = new DispatchRule(Data.Formula);
        foreach (Row row in Data.Examples)
        {
            Assert.That(rule.Accept(new(row.Zone, row.WeightKg)), Is.EqualTo(row.Accepted), row.ToString());
        }
    }

    [Test]
    public void WeightChecksCanSkipCarrier()
    {
        var context = new ExpressionContext();
        context.Imports.AddType(typeof(CountingCarrier), "carrier");
        context.Variables.DefineVariable("parcel", typeof(DispatchRule.Parcel));
        IGenericExpression<bool> rule = context.CompileGeneric<bool>(Data.Formula);
        foreach (Row row in Data.Examples)
        {
            context.Variables["parcel"] = new DispatchRule.Parcel(row.Zone, row.WeightKg);
            CountingCarrier.Calls = 0;
            Assert.That(rule.Evaluate(), Is.EqualTo(row.Accepted), row.ToString());
            Assert.That(CountingCarrier.Calls, Is.EqualTo(row.ExpectedCalls), row.ToString());
        }
    }

    [Test]
    public void ComparisonOptionDoesNotAffectImportedCode()
    {
        var context = new ExpressionContext();
        context.Options.StringComparison = StringComparison.OrdinalIgnoreCase;
        context.Imports.AddType(typeof(DispatchRule.Carrier), "carrier");
        context.Variables["parcel"] = new DispatchRule.Parcel("a", 10);
        Assert.That(context.CompileGeneric<bool>("parcel.Zone = \"A\"").Evaluate(), Is.True);
        Assert.That(context.CompileGeneric<bool>("carrier.Serves(parcel.Zone)").Evaluate(), Is.False);
    }
}
