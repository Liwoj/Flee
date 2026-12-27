using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class LocalizedRateTests
{
    private record Syntax(FormulaFormat Format, string Text, char DecimalSeparator, char ArgumentSeparator, bool Membership);
    private record Price(int Units, decimal Amount);
    private record Display(string Culture, string Text);
    private record Recipe(Syntax[] Formats, Price[] Amounts, string Ambiguous, Display[] Display);
    private static readonly Recipe Data = JsonSerializer.Deserialize<Recipe>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "localization.json")),
        new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } })!;

    [TestCase("en-US")]
    [TestCase("cs-CZ")]
    public void StoredFormatOverridesAmbientCulture(string culture)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            foreach (Syntax syntax in Data.Formats)
            {
                ExpressionContext context = LocalizedRate.CreateContext(syntax.Format);
                Assert.That(context.Options.ParseCulture, Is.EqualTo(CultureInfo.InvariantCulture));
                Assert.That(context.ParserOptions.DecimalSeparator, Is.EqualTo(syntax.DecimalSeparator));
                Assert.That(context.ParserOptions.FunctionArgumentSeparator, Is.EqualTo(syntax.ArgumentSeparator));
                Assert.That(context.CompileGeneric<bool>(Data.Ambiguous).Evaluate(), Is.EqualTo(syntax.Membership));

                foreach (Syntax stored in Data.Formats)
                {
                    var formula = new StoredFormula(stored.Text, syntax.Format);
                    if (stored.Format != syntax.Format)
                    {
                        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => new LocalizedRate(formula));
                        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.SyntaxError));
                        continue;
                    }

                    var rate = new LocalizedRate(formula);
                    foreach (Price row in Data.Amounts)
                    {
                        Assert.That(rate.Calculate(row.Units), Is.TypeOf<decimal>().And.EqualTo(row.Amount));
                    }

                    foreach (Display row in Data.Display)
                    {
                        Assert.That(rate.Calculate(4).ToString("F2", CultureInfo.GetCultureInfo(row.Culture)),
                            Is.EqualTo(row.Text));
                    }
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Test]
    public void RejectUnknownFormat() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LocalizedRate(new("1m", (FormulaFormat)99)));
}
