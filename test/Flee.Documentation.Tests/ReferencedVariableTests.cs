using System.Text.Json;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class ReferencedVariableTests
{
    private record Example(string Formula, string[] Names, bool Owner = false, bool Sensitive = false);
    private record Branch(bool Rush, string[] Reads);
    private record Recipe(Example[] Formulas, Branch[] Branches, Example[] Objects, Example[] Casing);
    private static readonly Recipe Data = JsonSerializer.Deserialize<Recipe>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "inputs.json")), JsonSerializerOptions.Web)!;

    [Test]
    public void DiscoverWithoutValues()
    {
        foreach (Example row in Data.Formulas)
        {
            Assert.That(RequiredInputs.Discover(row.Formula), Is.EqualTo(row.Names), row.Formula);
        }

        Assert.That(RequiredInputs.Discover("standard / 0m"), Is.EqualTo(new[] { "standard" }));
        ExpressionCompileException? error = Assert.Throws<ExpressionCompileException>(() => RequiredInputs.Discover("standard + unknownFee"));
        Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.UndefinedName));
    }

    [Test]
    public void ReferencesIncludeBothBranchesButOnlyOneRateIsRead()
    {
        Example formula = Data.Formulas.Single(row => row.Formula == "if(rush, express, standard)");
        var context = new ExpressionContext();
        context.Options.ParseCulture = System.Globalization.CultureInfo.InvariantCulture;
        var reads = new List<string>();
        bool rush = false;
        context.Variables.ResolveVariableType += (_, e) =>
        {
            e.VariableType = e.VariableName == "rush" ? typeof(bool) : typeof(decimal);
        };
        context.Variables.ResolveVariableValue += (_, e) =>
        {
            reads.Add(e.VariableName);
            e.VariableValue = e.VariableName switch
            {
                "rush" => rush,
                "express" => 10m,
                "standard" => 5m,
                _ => throw new InvalidOperationException(e.VariableName)
            };
        };
        IGenericExpression<decimal> rule = context.CompileGeneric<decimal>(formula.Formula);
        Assert.That(reads, Is.Empty);
        foreach (Branch row in Data.Branches)
        {
            rush = row.Rush;
            reads.Clear();
            Assert.That(rule.Evaluate(), Is.EqualTo(rush ? 10m : 5m));
            Assert.That(reads, Is.EqualTo(row.Reads));
            Assert.That(rule.Info.GetReferencedVariables(), Is.EquivalentTo(formula.Names));
        }
    }

    public sealed record Rates(decimal Standard, decimal Express);

    [Test]
    public void ObjectInputsAndOwnerMembers()
    {
        foreach (Example row in Data.Objects)
        {
            ExpressionContext context = row.Owner ? new ExpressionContext(new Rates(5m, 10m)) : new ExpressionContext();
            if (!row.Owner)
            {
                context.Variables.DefineVariable("rates", typeof(Rates));
            }

            CheckNames(context, row);
        }
    }

    [Test]
    public void NamesFollowContextComparison()
    {
        foreach (Example row in Data.Casing)
        {
            var context = new ExpressionContext();
            context.Options.CaseSensitive = row.Sensitive;
            foreach (string? name in row.Sensitive ? new[] { "rate", "Rate" } : new[] { "standard" })
            {
                context.Variables.DefineVariable(name, typeof(decimal));
            }

            CheckNames(context, row);
        }
    }

    private static void CheckNames(ExpressionContext context, Example row)
    {
        string[] names = context.CompileGeneric<decimal>(row.Formula).Info.GetReferencedVariables();
        Array.Sort(names, StringComparer.Ordinal);
        Assert.That(names, Is.EqualTo(row.Names), row.Formula);
    }
}
