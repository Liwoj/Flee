using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class OwnerExamplesTests
{
    private record Access(string Member, string Standard, string Expanded);
    private record Collision(string Key, string Expression, string Result);
    private record Tables(Access[] Access, Collision[] Collisions);

    private static Tables ReadTables() => JsonSerializer.Deserialize<Tables>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "owners.json")),
        JsonSerializerOptions.Web)!;

    private static void Check(ExpressionContext context, string formula, string expected)
    {
        if (expected is "UndefinedName" or "AmbiguousMatch")
        {
            ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileGeneric<decimal>(formula));
            Assert.That(error!.Reason, Is.EqualTo(Enum.Parse<CompileExceptionReason>(expected)), formula);
        }
        else
        {
            Assert.That(context.CompileGeneric<decimal>(formula).Evaluate(),
                Is.EqualTo(decimal.Parse(expected, CultureInfo.InvariantCulture)), formula);
        }
    }

    [Test]
    public void NamedAndImplicitReceivers() =>
        Assert.That(Owners.Compare(), Is.EqualTo((72m, 72m)));

    [Test]
    public void ChangeStateThenReplaceOnlyOneOwner() =>
        Assert.That(Owners.Quote(), Is.EqualTo((72m, 68m, 64m, 68m)));

    private sealed class SpecialStore : Owners.Store
    {
        public override decimal Rate { get; set; } = 0.30m;
    }

    [Test]
    public void OwnerCompatibilityAndSharedVariables()
    {
        var store = new Owners.Store();
        var c = new ExpressionContext(store);
        c.Variables["item"] = new Owners.Product(80m);
        IGenericExpression<decimal> first = c.CompileGeneric<decimal>("item.Price * (1m - Rate)");
        IGenericExpression<decimal> second = c.CompileGeneric<decimal>("item.Price - Discount(item.Price)");
        store.Rate = 0.15m;
        Assert.That((first.Evaluate(), second.Evaluate()), Is.EqualTo((68m, 68m)));
        store.Rate = 0.10m;
        first.Owner = new SpecialStore();
        Assert.That(first.Evaluate(), Is.EqualTo(56m));
        c.Variables["item"] = new Owners.Product(100m);
        Assert.That(first.Evaluate(), Is.EqualTo(70m));
        Assert.That(second.Evaluate(), Is.EqualTo(90m));
        Assert.Throws<ArgumentException>(() => first.Owner = new object());
        Assert.Throws<ArgumentNullException>(() => first.Owner = null!);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OwnerVisibility(bool expanded)
    {
        Access[] rows = ReadTables().Access;
        Assert.That(rows, Has.Length.EqualTo(4));
        var c = new ExpressionContext(new Owners.StoreRates());
        if (expanded)
        {
            c.Options.OwnerMemberAccess = BindingFlags.Public | BindingFlags.NonPublic;
        }

        foreach (Access row in rows)
        {
            Check(c, row.Member, expanded ? row.Expanded : row.Standard);
        }
    }

    [Test]
    public void ConflictingNames()
    {
        Collision[] rows = ReadTables().Collisions;
        Assert.That(rows, Has.Length.EqualTo(5));
        foreach (Collision row in rows)
        {
            var c = new ExpressionContext(new Owners.Store());
            VariableCollection v = c.Variables;
            switch (row.Key)
            {
                case "variable":
                    v["Rate"] = 0.50m;
                    break;
                case "variableCallback":
                    v.ResolveVariableType += (_, e) => e.VariableType = typeof(decimal);
                    v.ResolveVariableValue += (_, e) => e.VariableValue = 0.40m;
                    break;
                case "functionCallback":
                    v.ResolveFunction += (_, e) => e.ReturnType = typeof(decimal);
                    v.InvokeFunction += (_, e) => e.Result = 40m;
                    break;
                case "import":
                    c.Imports.AddType(typeof(RetailPricing));
                    break;
                case "named":
                    v["other"] = new Owners.Store { Rate = 0.70m };
                    break;
                default:
                    throw new InvalidDataException(row.Key);
            }
            Check(c, row.Expression, row.Result);
        }
    }

    [Test]
    public void SmallOwner()
    {
        var c = new ExpressionContext(new Owners.PricingContext { DiscountRate = 0.10m });
        Check(c, "Discount(100m)", "10");
    }
}
