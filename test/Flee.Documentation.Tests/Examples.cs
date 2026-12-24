using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Flee.PublicTypes;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public record Input(string Type, string Value);
public record Options(bool Checked = false, bool IntegersAsDoubles = false,
    RealLiteralDataType RealLiteralDataType = RealLiteralDataType.Double);
public record Separators(char? DecimalSeparator, char? FunctionArgumentSeparator);
public record Settings(string? Culture = null, string[]? Imports = null,
    Dictionary<string, Input>? Variables = null, Options? Options = null, Separators? ParserOptions = null)
{
    public ExpressionContext Create()
    {
        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.GetCultureInfo(Culture ?? "");
        if (Options != null)
        {
            context.Options.Checked = Options.Checked;
            context.Options.IntegersAsDoubles = Options.IntegersAsDoubles;
            context.Options.RealLiteralDataType = Options.RealLiteralDataType;
        }
        if (ParserOptions != null)
        {
            var parser = context.ParserOptions;
            if (ParserOptions.DecimalSeparator is char point) parser.DecimalSeparator = point;
            if (ParserOptions.FunctionArgumentSeparator is char comma) parser.FunctionArgumentSeparator = comma;
            parser.RecreateParser();
        }
        foreach (var name in Imports ?? [])
            context.Imports.AddType(name == "System.Math" ? typeof(Math) : throw new InvalidDataException(name));
        foreach (var (name, input) in Variables ?? [])
            context.Variables.Add(name, Examples.Parse(input.Value, Examples.Resolve(input.Type)));
        return context;
    }
}

public record Example(string Expression, JsonElement Result, string? Type,
    string? CompileError, string? EvaluationError, string? Tolerance, string? Operation);
public record Group(Settings? Context, Example[] Examples);
public record Document([property: JsonPropertyName("$schema")] string? Schema, Dictionary<string, Group> Groups);

public class Examples
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter<RealLiteralDataType>(allowIntegerValues: false) }
    };

    internal static Type Resolve(string name) =>
        new[] { typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
            typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double),
            typeof(decimal), typeof(char), typeof(string), typeof(DateTime), typeof(TimeSpan) }
            .Single(t => t.Name == name);

    private const NumberStyles FloatingPoint = NumberStyles.AllowLeadingSign |
        NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;

    internal static object Parse(string value, Type type)
    {
        var culture = CultureInfo.InvariantCulture;
        if (type == typeof(double)) return double.Parse(value, FloatingPoint, culture);
        if (type == typeof(float)) return float.Parse(value, FloatingPoint, culture);
        if (type == typeof(decimal))
        {
            // Decimal.Parse can round excess digits. Compare the represented fraction
            // with the supplied digits, allowing insignificant trailing zeros.
            var number = decimal.Parse(value, NumberStyles.AllowLeadingSign |
                NumberStyles.AllowDecimalPoint, culture);
            var point = value.IndexOf('.');
            if (point >= 0)
            {
                var fraction = value[(point + 1)..].TrimEnd('0');
                var actual = number.ToString("0.############################", culture);
                if (fraction != (actual.Split('.').ElementAtOrDefault(1) ?? ""))
                    throw new FormatException($"Decimal cannot represent {value} exactly.");
            }
            return number;
        }
        if (type == typeof(DateTime))
            return DateTime.ParseExact(value, ["s", "O"], culture, DateTimeStyles.RoundtripKind);
        if (type == typeof(TimeSpan)) return TimeSpan.ParseExact(value, "c", culture);
        return Convert.ChangeType(value, type, culture)!;
    }

    private static IEnumerable<TestCaseData> Cases()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Examples");
        var files = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories);
        if (files.Length == 0) throw new InvalidDataException(root);
        foreach (var file in files)
        {
            var doc = JsonSerializer.Deserialize<Document>(File.ReadAllText(file), Json)!;
            if (doc.Groups.Count == 0) throw new InvalidDataException(file);
            foreach (var (key, group) in doc.Groups)
            {
                if (group.Examples.Length == 0) throw new InvalidDataException(key);
                foreach (var item in group.Examples)
                    yield return new TestCaseData(item, group.Context)
                        .SetName($"{Path.GetRelativePath(root, file)} / {key} / {item.Expression}");
            }
        }
    }

    [TestCaseSource(nameof(Cases))]
    public void Evaluate(Example item, Settings? settings)
    {
        var context = (settings ?? new Settings()).Create();
        var hasResult = item.Result.ValueKind != JsonValueKind.Undefined;
        if (string.IsNullOrWhiteSpace(item.Expression) || hasResult != (item.Type != null)
            || (item.Tolerance != null && item.Result.ValueKind != JsonValueKind.String)
            || new[] { hasResult, item.CompileError != null, item.EvaluationError != null }.Count(x => x) != 1)
            throw new InvalidDataException(item.Expression);

        if (item.CompileError != null)
        {
            var error = Assert.Throws<ExpressionCompileException>(() => context.CompileDynamic(item.Expression));
            Assert.That(error!.Reason.ToString(), Is.EqualTo(item.CompileError));
            return;
        }

        var compiled = context.CompileDynamic(item.Expression);
        if (item.EvaluationError != null)
        {
            var exception = item.EvaluationError switch
            {
                "DivideByZeroException" => typeof(DivideByZeroException),
                "OverflowException" => typeof(OverflowException),
                _ => throw new InvalidDataException(item.EvaluationError)
            };
            Assert.Throws(exception, () => compiled.Evaluate());
            return;
        }

        var type = Resolve(item.Type!);
        Assert.That(compiled.Context.Options.ResultType, Is.EqualTo(type));
        var actual = compiled.Evaluate();
        if (item.Result.GetString() is not string value)
        {
            Assert.That(actual, Is.Null);
            return;
        }

        Assert.That(actual, Is.TypeOf(type));
        var expected = Parse(value, type);
        if (item.Tolerance == null)
            Assert.That(actual, Is.EqualTo(expected));
        else
        {
            var delta = double.Parse(item.Tolerance, FloatingPoint, CultureInfo.InvariantCulture);
            if (!double.IsFinite(delta) || delta < 0 || expected is not (double or float))
                throw new InvalidDataException(item.Tolerance);
            Assert.That(actual, Is.EqualTo(expected).Within(delta));
        }
    }

    [Test]
    public async Task FirstExpressionPrintsBothShippingQuotes()
    {
        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "Flee.FirstExpression.dll") },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        start.Environment["DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"] = "1";
        using var process = System.Diagnostics.Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"First expression exceeded 30 seconds. {await stderr}");
        }
        var output = await stdout;
        Assert.That(process.ExitCode, Is.Zero, await stderr);
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ShippingOutput.txt"));
        Assert.That(output, Is.EqualTo(expected.ReplaceLineEndings()));
    }

    [Test]
    public void SameRuleReadsUpdatedStock()
    {
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "stock-results.json"));
        Assert.That(StockChecks.Run(), Is.EqualTo(JsonSerializer.Deserialize<bool[]>(expected)));
    }

    [TestCase(9, 9, true)]
    [TestCase(9, 10, false)]
    [TestCase(9, 0, false)]
    public void CheckStock(int available, int requested, bool expected) =>
        Assert.That(new Inventory().CanShip(available, requested), Is.EqualTo(expected));
}
