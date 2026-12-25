using System.Text.Json;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public class NumericPromotions
{
    private record Matrix(string[] Columns, Dictionary<string, string?[]> Rows);

    private static IEnumerable<TestCaseData> Cells()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "numeric-promotions.json");
        var matrix = JsonSerializer.Deserialize<Matrix>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        string[] types = ["Byte", "SByte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64",
            "Single", "Double", "Decimal", "Char"];
        if (matrix.Columns.Length != types.Length || !types.ToHashSet().SetEquals(matrix.Columns)
            || !types.ToHashSet().SetEquals(matrix.Rows.Keys))
            throw new InvalidDataException("Incomplete promotion matrix");

        foreach (var (left, row) in matrix.Rows)
        {
            if (row.Length != matrix.Columns.Length) throw new InvalidDataException(left);
            foreach (var (index, right) in matrix.Columns.Index())
            foreach (var (op, value) in new[] { ("+", 8), ("-", 4), ("*", 12), ("/", 3), ("%", 0) })
                yield return new TestCaseData(left, op, right, row[index], value)
                    .SetName($"Numeric promotion / {left} {op} {right}");
        }
    }

    [TestCaseSource(nameof(Cells))]
    public void CheckResult(string left, string op, string right, string? expected, int value)
    {
        var context = new ExpressionContext();
        context.Variables["lhs"] = Convert.ChangeType(6, Examples.Resolve(left));
        context.Variables["rhs"] = Convert.ChangeType(2, Examples.Resolve(right));
        var expression = $"lhs {op} rhs";
        if (expected == null)
        {
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(expression));
            Assert.That(error!.Reason, Is.EqualTo(CompileExceptionReason.TypeMismatch));
            return;
        }

        var compiled = context.CompileDynamic(expression);
        var type = Examples.Resolve(expected);
        Assert.That(compiled.Context.Options.ResultType, Is.EqualTo(type));
        var actual = compiled.Evaluate();
        Assert.That(actual, Is.TypeOf(type));
        Assert.That(actual, Is.EqualTo(Convert.ChangeType(value, type)));
    }
}
