using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ConfigurationExamplesTests
{
    private record Option(string Name, string Type, string Default);

    [TestCase("en-US")]
    [TestCase("cs-CZ")]
    public void ReferenceMatchesPublicPropertiesAndDefaults(string cultureName)
    {
        Dictionary<string, Option[]> tables = JsonSerializer.Deserialize<Dictionary<string, Option[]>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "options.json")),
            new JsonSerializerOptions(JsonSerializerOptions.Strict) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo culture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var context = new ExpressionContext();
            foreach (object target in new object[] { context.Options, context.ParserOptions })
            {
                Type type = target.GetType();
                PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
                Option[] rows = tables[type.Name];
                Assert.That(rows.Select(r => r.Name), Is.EqualTo(properties.Select(p => p.Name).Order(StringComparer.Ordinal)),
                    $"Missing, extra or unordered properties on {type.Name}");
                foreach (Option row in rows)
                {
                    PropertyInfo property = type.GetProperty(row.Name)!;
                    string label = $"{type.Name}.{row.Name}";
                    Assert.That(property.PropertyType.Name, Is.EqualTo(row.Type), label);
                    object? expected = row.Default switch
                    {
                        "CultureInfo.CurrentCulture" => culture,
                        "DateTimeFormat.ShortDatePattern" => culture.DateTimeFormat.ShortDatePattern,
                        "NumberFormat.NumberDecimalSeparator" => Convert.ToChar(culture.NumberFormat.NumberDecimalSeparator),
                        "TextInfo.ListSeparator" => Convert.ToChar(culture.TextInfo.ListSeparator),
                        "null" => null,
                        "false" => false,
                        "true" => true,
                        _ => Enum.Parse(property.PropertyType, row.Default)
                    };
                    Assert.That(property.GetValue(target), Is.EqualTo(expected), label);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Test]
    public void RejectInvalidOptionAssignments()
    {
        ExpressionOptions options = new ExpressionContext().Options;
        options.ResultType = typeof(double);
        Assert.Throws<ArgumentNullException>(() => options.ResultType = null!);
        Assert.Throws<ArgumentNullException>(() => options.ParseCulture = null!);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.RealLiteralDataType = (RealLiteralDataType)999);
        var invalid = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        invalid.NumberFormat.NumberDecimalSeparator = "..";
        Assert.Throws<FormatException>(() => options.ParseCulture = invalid);
        invalid.NumberFormat.NumberDecimalSeparator = ".";
        invalid.TextInfo.ListSeparator = ",,";
        Assert.Throws<FormatException>(() => options.ParseCulture = invalid);
    }

    [Test]
    public void DateFormatAppliesWithoutRebuildingTheParser()
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        const string text = "#01/02/2026#.Month";
        IGenericExpression<int> first = c.CompileGeneric<int>(text);
        c.ParserOptions.DateTimeFormat = "dd/MM/yyyy";
        Assert.That(c.CompileGeneric<int>(text).Evaluate(), Is.EqualTo(2));
        Assert.That(first.Evaluate(), Is.EqualTo(1));
    }

    public sealed class Matrix
    {
        public int this[int row, int column] => row * 10 + column;
    }

    [Test]
    public void ParserChangesApplyToNewTokensAfterRecreation()
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        ExpressionParserOptions parser = c.ParserOptions;
        c.Variables["matrix"] = new Matrix();
        c.Variables["row"] = 1;
        c.Variables["column"] = 2;
        const string text = "matrix[row; column]";
        parser.FunctionArgumentSeparator = ';';
        Assert.That(Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic(text))!.Reason,
            Is.EqualTo(CompileExceptionReason.SyntaxError));
        parser.RecreateParser();
        Assert.That(c.CompileGeneric<int>(text).Evaluate(), Is.EqualTo(12));
        parser.RequireDigitsBeforeDecimalPoint = true;
        Assert.That(c.CompileGeneric<double>(".5").Evaluate(), Is.EqualTo(0.5));
        parser.RecreateParser();
        Assert.That(Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic(".5"))!.Reason,
            Is.EqualTo(CompileExceptionReason.SyntaxError));
        c.Options.ParseCulture = CultureInfo.GetCultureInfo("cs-CZ");
        Assert.That(parser.RequireDigitsBeforeDecimalPoint, Is.True);
    }

    [Test]
    public void ReassigningCultureResetsOverridesAndRebuildsParser()
    {
        ExpressionContext c = Configuration.Create();
        ExpressionParserOptions p = c.ParserOptions;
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
        ExpressionCompileException? failure = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic(text));
        Assert.That(failure!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
        c.ParserOptions.RecreateParser();
        Assert.That(c.CompileGeneric<decimal>(text).Evaluate(), Is.EqualTo(1.5m));
    }

    [Test]
    public void ChangingNameComparisonClearsRegistrations()
    {
        var c = new ExpressionContext();
        c.Variables["Count"] = 7;
        IGenericExpression<int> count = c.CompileGeneric<int>("Count");
        Assert.That(count.Evaluate(), Is.EqualTo(7));
        c.Options.CaseSensitive = true;
        Assert.That(c.Variables.Count, Is.Zero);
        Assert.That(count.Evaluate(), Is.Zero);
        c.Variables["Count"] = 9;
        c.Options.CaseSensitive = true;
        Assert.That(count.Evaluate(), Is.EqualTo(9));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => c.CompileDynamic("count"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void OverflowPolicyIsCompiled()
    {
        (IGenericExpression<int>? first, IGenericExpression<int>? second) = Configuration.CompileBoth();
        Assert.Throws<OverflowException>(() => first.Evaluate());
        Assert.That(second.Evaluate(), Is.EqualTo(int.MinValue));
    }

    [Test]
    public void PricingProfilesHaveIndependentInputs()
    {
        ExpressionContext a = Configuration.CreatePricingContext();
        ExpressionContext b = Configuration.CreatePricingContext();
        const string text = "amount - pricing.Discount(amount)";
        IGenericExpression<decimal> first = a.CompileGeneric<decimal>(text);
        IGenericExpression<decimal> second = b.CompileGeneric<decimal>(text);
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
        Assembly[] previous = AppDomain.CurrentDomain.GetAssemblies();
        context.Options.EmitToAssembly = true;
        IGenericExpression<int> expression = context.CompileGeneric<int>("2 + 3");
        Assert.That(expression.Evaluate(), Is.EqualTo(5));
        Assert.That(AppDomain.CurrentDomain.GetAssemblies().Except(previous)
            .Any(a => a.IsDynamic && a.GetName().Name == "FleeExpression"), Is.True);

        // The JIT can end the expression's lifetime after Evaluate. Keep it alive through
        // the assembly check so the GC cannot unload its diagnostic assembly before we inspect it.
        GC.KeepAlive(expression);
    }
}
