using System.Reflection;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ImportExamplesTests
{
    private static void Fails(ExpressionContext context, string formula,
        CompileExceptionReason reason = CompileExceptionReason.UndefinedName)
    {
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(formula));
        Assert.That(error!.Reason, Is.EqualTo(reason));
    }

    [TestCase("")]
    [TestCase("math")]
    [TestCase("calculator")]
    public void TypeImport(string name)
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (name == "")
        {
            c.Imports.AddType(typeof(Math));
        }
        else
        {
            c.Imports.AddType(typeof(Math), name);
        }

        c.Imports.AddType(typeof(RetailPricing), name);
        string prefix = name == "" ? "" : name + ".";
        object Read(string expression) => c.CompileDynamic(prefix + expression).Evaluate();
        Assert.That(Read("Sqrt(81)"), Is.EqualTo(9d));
        Assert.That(Read("Abs(-7)"), Is.EqualTo(7));
        Assert.That(Read("Max(12, 8)"), Is.EqualTo(12));
        Assert.That(Read("PI"), Is.EqualTo(Math.PI));
        Assert.That(Read("FreeShippingThreshold"), Is.EqualTo(500m));
        if (name != "")
        {
            Fails(c, "Sqrt(81)");
        }
    }

    [Test]
    public void PricingRules()
    {
        Func<decimal, decimal> price = Imports.CompilePrice();
        Assert.That(price(1200m), Is.EqualTo(1080m));
        Assert.That(price(500m), Is.EqualTo(500m));
        Assert.That(price(400m), Is.EqualTo(449m));
    }

    [Test]
    public void SelectMethods()
    {
        ExpressionContext c = Imports.SelectedMethods();
        Assert.That(c.CompileDynamic("math.Sqrt(81)").Evaluate(), Is.EqualTo(9d));
        Assert.That(c.CompileDynamic("math.Abs(-7)").Evaluate(), Is.EqualTo(7));
        Fails(c, "math.Abs(-7m)");
        Fails(c, "math.PI");
        Assert.Throws<AmbiguousMatchException>(() =>
            c.Imports.AddMethod(nameof(Math.Abs), typeof(Math), "math"));
    }

    [Test]
    public void BuiltInTypes()
    {
        var c = new ExpressionContext();
        Fails(c, "int.MaxValue");
        c.Imports.ImportBuiltinTypes();
        Assert.That(c.Imports.RootImport.Select(import => import.Name), Is.EquivalentTo(
            "boolean byte sbyte short ushort int uint long ulong single double decimal char object string".Split(' ')));
        Assert.That(c.CompileDynamic("int.MaxValue").Evaluate(), Is.EqualTo(int.MaxValue));
        Assert.That(c.CompileDynamic("string.Empty").Evaluate(), Is.EqualTo(""));
        Assert.That(c.CompileDynamic("double.NaN").Evaluate(), Is.NaN);
        Assert.That(c.CompileDynamic("boolean.TrueString").Evaluate(), Is.EqualTo("True"));
        Assert.That(c.CompileDynamic("single.MaxValue").Evaluate(), Is.EqualTo(float.MaxValue));
    }

    [Test]
    public void DiscountCollision()
    {
        ExpressionContext c = Imports.SeparateNames();
        Assert.That(c.CompileDynamic("retail.Discount(amount)").Evaluate(), Is.EqualTo(120m));
        Assert.That(c.CompileDynamic("wholesale.Discount(amount)").Evaluate(), Is.EqualTo(180m));
        var global = new ExpressionContext();
        global.Imports.AddType(typeof(RetailPricing));
        global.Imports.AddType(typeof(WholesalePricing));
        global.Variables["amount"] = 1200m;
        Fails(global, "Discount(amount)", CompileExceptionReason.AmbiguousMatch);
    }

    [Test]
    public void CastImportedType()
    {
        Assert.That(Imports.CastImportedType(), Is.EqualTo(new DateTime(2026, 1, 1)));
    }

    [Test]
    public void NestedNamespaces()
    {
        ExpressionContext c = Imports.Nested();
        NamespaceImport root = c.Imports.RootImport;
        ImportBase tools = root.Single();
        Assert.That(root.Contains(tools), Is.True);
        Assert.That(c.CompileDynamic("tools.Math.Abs(-2)").Evaluate(), Is.EqualTo(2));
        Assert.That(root.Remove(tools), Is.True);
        Assert.That(root.Count, Is.Zero);
        Fails(c, "tools.Math.Abs(-2)");
        c.Imports.AddType(typeof(Math), "tools.math");
        Fails(c, "tools.math.Sqrt(81)");
    }

    [Test]
    public void ClearingImportsOnlyAffectsFutureCompilation()
    {
        (ExpressionContext? context, double result) = Imports.ClearImports();
        Assert.That(result, Is.EqualTo(9d));
        Fails(context, "math.Sqrt(81)");
    }
}
