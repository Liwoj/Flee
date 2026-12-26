using System.Globalization;
using System.Reflection;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ConfigurationExamplesTests
{
    [Test]
    public void FreshContextDefaults()
    {
        var context = new ExpressionContext();
        var culture = CultureInfo.CurrentCulture;
        var options = context.Options;
        var parser = context.ParserOptions;
        Assert.That(options.ParseCulture, Is.EqualTo(culture));
        Assert.That(options.Checked, Is.False);
        Assert.That(options.CaseSensitive, Is.False);
        Assert.That(options.StringComparison, Is.EqualTo(StringComparison.Ordinal));
        Assert.That(options.IntegersAsDoubles, Is.False);
        Assert.That(options.RealLiteralDataType, Is.EqualTo(RealLiteralDataType.Double));
        Assert.That(options.ResultType, Is.Null);
        Assert.That(options.OwnerMemberAccess, Is.EqualTo(BindingFlags.Public));
        Assert.That(options.EmitToAssembly, Is.False);
        Assert.That(parser.RequireDigitsBeforeDecimalPoint, Is.False);
        Assert.That(parser.DecimalSeparator.ToString(), Is.EqualTo(culture.NumberFormat.NumberDecimalSeparator));
        Assert.That(parser.FunctionArgumentSeparator.ToString(), Is.EqualTo(culture.TextInfo.ListSeparator));
        Assert.That(parser.DateTimeFormat, Is.EqualTo(culture.DateTimeFormat.ShortDatePattern));
    }

    [Test]
    public void ReassigningCultureResetsOverridesAndRebuildsParser()
    {
        var c = Configuration.Create();
        var p = c.ParserOptions;
        Assert.That((p.DecimalSeparator, p.FunctionArgumentSeparator, p.DateTimeFormat),
            Is.EqualTo((',', ';', "yyyy-MM-dd")));
        Assert.That(c.CompileGeneric<decimal>("if(true; 1,5m; 0m)").Evaluate(), Is.EqualTo(1.5m));
        Assert.That(c.CompileGeneric<int>("#2026-03-04#.Month").Evaluate(), Is.EqualTo(3));
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        Assert.That((p.DecimalSeparator, p.FunctionArgumentSeparator, p.DateTimeFormat),
            Is.EqualTo(('.', ',', "MM/dd/yyyy")));
        Assert.That(c.CompileGeneric<decimal>("if(true, 1.5m, 0m)").Evaluate(), Is.EqualTo(1.5m));
    }

    [Test]
    public void DirectSeparatorChangesRequireRecreation()
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        c.ParserOptions.DecimalSeparator = ',';
        c.ParserOptions.FunctionArgumentSeparator = ';';
        const string text = "if(true; 1,5m; 0m)";
        var failure = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic(text));
        Assert.That(failure!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        c.ParserOptions.RecreateParser();
        Assert.That(c.CompileGeneric<decimal>(text).Evaluate(), Is.EqualTo(1.5m));
    }

    [Test]
    public void ChangingNameComparisonClearsRegistrations()
    {
        var c = new ExpressionContext();
        c.Variables["Count"] = 7;
        var count = c.CompileGeneric<int>("Count");
        Assert.That(count.Evaluate(), Is.EqualTo(7));
        c.Options.CaseSensitive = true;
        Assert.That(c.Variables.Count, Is.Zero);
        Assert.That(count.Evaluate(), Is.Zero);
        c.Variables["Count"] = 9;
        c.Options.CaseSensitive = true;
        Assert.That(count.Evaluate(), Is.EqualTo(9));
        var error = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic("count"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void OverflowPolicyIsCompiled()
    {
        var (first, second) = Configuration.CompileBoth();
        Assert.Throws<OverflowException>(() => first.Evaluate());
        Assert.That(second.Evaluate(), Is.EqualTo(int.MinValue));
    }

    [Test]
    public void PricingProfilesHaveIndependentInputs()
    {
        var a = Configuration.CreatePricingContext();
        var b = Configuration.CreatePricingContext();
        const string text = "amount - pricing.Discount(amount)";
        var first = a.CompileGeneric<decimal>(text);
        var second = b.CompileGeneric<decimal>(text);
        a.Variables["amount"] = 1200m;
        b.Variables["amount"] = 400m;
        Assert.That(first.Evaluate(), Is.EqualTo(1080m));
        Assert.That(second.Evaluate(), Is.EqualTo(400m));
        Assert.That(a.CompileGeneric<decimal>("amount * 1.25m").Evaluate(), Is.EqualTo(1500m));
    }

    [Test]
    public void OptionalEmissionCreatesAnAdditionalDynamicAssembly()
    {
        var context = new ExpressionContext();
        var previous = AppDomain.CurrentDomain.GetAssemblies();
        context.Options.EmitToAssembly = true;
        Assert.That(context.CompileGeneric<int>("2 + 3").Evaluate(), Is.EqualTo(5));
        Assert.That(AppDomain.CurrentDomain.GetAssemblies().Except(previous).Any(a => a.IsDynamic), Is.True);
    }
}
