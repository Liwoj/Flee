using System.Globalization;
using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class CloningExamplesTests
{
    [Test]
    public void IndependentAssignments()
    {
        Assert.That(Cloning.Shared(), Is.EqualTo((50, 100)));
        Assert.That(Cloning.CopyContext(), Is.EqualTo((20, 50)));
        Assert.That(Cloning.CopyExpression(), Is.EqualTo((20, 50)));
        (object? original, object? copy) = Cloning.CopyDynamic();
        Assert.That(original, Is.TypeOf<int>().And.EqualTo(20));
        Assert.That(copy, Is.TypeOf<int>().And.EqualTo(50));
    }

    [Test]
    public void ReplacingABasketOnlyChangesOneCollection() =>
        Assert.That(Cloning.Baskets(), Is.EqualTo(new[] { (13, 11, 15), (13, 21, 15) }));

    [Test]
    public void ClonedExpressionKeepsItsCurrentOwner() =>
        Assert.That(Cloning.OwnerRates(), Is.EqualTo((0.20m, 0.20m, 0.10m)));

    [Test]
    public void ClonesKeepTheSameCallbackTarget() =>
        Assert.That(Cloning.ReadStock(), Is.EqualTo((12, 12, 12)));

    [Test]
    public void RebuildDependenciesInTheirNewContext()
    {
        ((int, int, int)[] Steps, int Original, int Rebound, int OriginalAfter, int CopyAfter) totals = Cloning.Totals();
        Assert.That(totals.Steps, Is.EqualTo(new[] { (2, 29, 29), (3, 29, 29), (3, 53, 53) }));
        Assert.That((totals.Original, totals.Rebound), Is.EqualTo((53, 41)));
        Assert.That(totals.OriginalAfter, Is.EqualTo(65));
        Assert.That(totals.CopyAfter, Is.EqualTo(41));
    }

    [Test]
    public void SeparateConfiguration()
    {
        var c = new ExpressionContext();
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        c.Imports.AddType(typeof(Math), "math");
        c.Variables["n"] = int.MaxValue;
        ExpressionContext copy = c.Clone();
        copy.Options.Checked = true;
        copy.ParserOptions.DecimalSeparator = ',';
        copy.ParserOptions.FunctionArgumentSeparator = ';';
        copy.ParserOptions.RecreateParser();
        copy.Imports.RootImport.Clear();
        Assert.That(c.CompileGeneric<int>("n + 1").Evaluate(), Is.EqualTo(int.MinValue));
        IGenericExpression<int> addition = copy.CompileGeneric<int>("n + 1");
        Assert.Throws<OverflowException>(() => addition.Evaluate());
        Assert.That(c.CompileGeneric<double>("math.Sqrt(2.25)").Evaluate(), Is.EqualTo(1.5));
        Assert.That(copy.CompileGeneric<double>("1,5").Evaluate(), Is.EqualTo(1.5));
        Assert.Throws<ExpressionCompileException>(() => copy.CompileDynamic("math.Sqrt(81)"));
    }

    private record Row(string Resource, string Same, string Context, string Expression);

    [TestCase("same")]
    [TestCase("context")]
    [TestCase("expression")]
    public void SharingMatrix(string operation)
    {
        Row[] rows = JsonSerializer.Deserialize<Row[]>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cloning.json")), JsonSerializerOptions.Web)!;
        Dictionary<string, string> expected = rows.ToDictionary(r => r.Resource, r => operation switch
        {
            "same" => r.Same,
            "context" => r.Context,
            _ => r.Expression
        });

        var c = new ExpressionContext(new Owners.Store());
        c.Options.Checked = true;
        c.Options.ParseCulture = CultureInfo.InvariantCulture;
        c.Imports.AddType(typeof(Math), "math");
        c.Variables["basket"] = new Cloning.Basket();
        c.Variables["units"] = 2;
        c.Variables["subtotal"] = c.CompileGeneric<int>("units * 12");
        int stock = 7, resolutions = 0;
        c.Variables.ResolveVariableType += (_, e) =>
        {
            if (e.VariableName == "stock")
            { resolutions++; e.VariableType = typeof(int); }
        };
        EventHandler<ResolveVariableValueEventArgs> read = (_, e) => e.VariableValue = stock;
        c.Variables.ResolveVariableValue += read;
        IGenericExpression<int> original = c.CompileGeneric<int>("stock");
        Assert.That(original.Context, Is.Not.SameAs(c));
        Assert.That(original.Context.Variables, Is.SameAs(c.Variables));
        resolutions = 0;
        IGenericExpression<int> next = operation switch
        {
            "same" => c.CompileGeneric<int>(original.Text),
            "context" => c.Clone().CompileGeneric<int>(original.Text),
            _ => (IGenericExpression<int>)original.Clone()
        };

        ExpressionContext other = next.Context;
        VariableCollection v = other.Variables;
        string initial = operation == "same" ? "Shared" : "Shared initially";
        string config = operation == "same" ? "Captured" : "Copied";
        var observed = new Dictionary<string, string>
        {
            ["Compiled code"] = resolutions == 0 ? "Reused" : "Compile again",
            ["Variable collection"] = ReferenceEquals(v, c.Variables) ? "Shared" : "Separate",
            ["Owner object"] = ReferenceEquals(original.Owner, next.Owner) ? "Shared initially" : "Separate",
            ["Mutable objects in variables"] = ReferenceEquals(v["basket"], c.Variables["basket"]) ? initial : "Separate",
            ["Expression-valued variables"] = ReferenceEquals(v["subtotal"], c.Variables["subtotal"]) ? initial : "Separate",
            ["Compilation options"] = other.Options.Checked && !ReferenceEquals(other.Options, original.Context.Options) ? config : "Shared",
            ["Parser settings"] = other.ParserOptions.DecimalSeparator == '.' && !ReferenceEquals(other.ParserOptions, original.Context.ParserOptions) ? config : "Shared",
            ["Imports"] = other.Imports.RootImport.Count == 1 && !ReferenceEquals(other.Imports.RootImport, original.Context.Imports.RootImport) ? config : "Shared"
        };
        v["units"] = 3;
        observed["Variable assignments"] = (int)c.Variables["units"] == 3 ? "Shared" : "Independent";
        stock = 12;
        observed["Callback targets"] = original.Evaluate() == 12 && next.Evaluate() == 12 ? initial : "Separate";
        Assert.That(observed, Is.EquivalentTo(expected));

        v.ResolveVariableValue -= read;
        v.ResolveVariableValue += (_, e) => e.VariableValue = 20;
        Assert.That(next.Evaluate(), Is.EqualTo(20));
        Assert.That(original.Evaluate(), Is.EqualTo(operation == "same" ? 20 : 12));
    }
}
