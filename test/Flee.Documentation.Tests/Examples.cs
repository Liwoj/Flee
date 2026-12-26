using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Flee.PublicTypes;
using FormulaExamples;
using NUnit.Framework;

namespace Flee.Documentation.Tests;

public record Input(string Type, [property: JsonRequired] string? Value);
public record Options(bool Checked = false, bool IntegersAsDoubles = false,
    RealLiteralDataType RealLiteralDataType = RealLiteralDataType.Double,
    bool? CaseSensitive = null, StringComparison? StringComparison = null);
public record ParserSettings(char? DecimalSeparator, char? FunctionArgumentSeparator, string? DateTimeFormat,
    bool? RequireDigitsBeforeDecimalPoint);
public record Settings(string? Culture = null, string[]? Imports = null,
    Dictionary<string, Input>? Variables = null, Options? Options = null, ParserSettings? ParserOptions = null,
    Dictionary<string, string>? NamedImports = null, bool SampleOrder = false, string? SampleOwner = null)
{
    private static Type ImportType(string name) => name switch
    {
        "System.Math" => typeof(Math),
        "OrderFunctions" => typeof(OrderFunctions),
        "OrderExtensions" => typeof(OrderExtensions),
        _ => throw new InvalidDataException(name)
    };

    private static Type? CollectionType(string name) => name switch
    {
        "Int32[]" => typeof(int[]),
        "Int32[][]" => typeof(int[][]),
        "List<string>" => typeof(List<string>),
        "Dictionary<string, int>" => typeof(Dictionary<string, int>),
        _ => null
    };

    public ExpressionContext Create()
    {
        var pricing = SampleOwner switch
        {
            null => null,
            "Pricing" => new Pricing(),
            _ => throw new InvalidDataException(SampleOwner)
        };
        var context = pricing == null ? new ExpressionContext() : new ExpressionContext(pricing);
        if (pricing != null) context.Variables["pricing"] = pricing;
        context.Options.ParseCulture = CultureInfo.GetCultureInfo(Culture ?? "");
        if (Options != null)
        {
            if (Options.CaseSensitive is bool sensitive) context.Options.CaseSensitive = sensitive;
            if (Options.StringComparison is StringComparison comparison) context.Options.StringComparison = comparison;
            context.Options.Checked = Options.Checked;
            context.Options.IntegersAsDoubles = Options.IntegersAsDoubles;
            context.Options.RealLiteralDataType = Options.RealLiteralDataType;
        }
        if (ParserOptions != null)
        {
            var parser = context.ParserOptions;
            if (ParserOptions.DecimalSeparator is char point) parser.DecimalSeparator = point;
            if (ParserOptions.FunctionArgumentSeparator is char comma) parser.FunctionArgumentSeparator = comma;
            if (ParserOptions.DateTimeFormat is string format) parser.DateTimeFormat = format;
            if (ParserOptions.RequireDigitsBeforeDecimalPoint is bool required)
                parser.RequireDigitsBeforeDecimalPoint = required;
            parser.RecreateParser();
        }
        foreach (var name in Imports ?? [])
            context.Imports.AddType(ImportType(name));
        foreach (var (prefix, name) in NamedImports ?? [])
            context.Imports.AddType(ImportType(name), prefix);
        if (SampleOrder)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "order.json");
            var order = JsonSerializer.Deserialize<Order>(File.ReadAllText(path), JsonSerializerOptions.Web);
            context.Variables.Add("order", order ?? throw new InvalidDataException(path));
        }
        foreach (var (name, input) in Variables ?? [])
        {
            var collection = CollectionType(input.Type);
            if (input.Value == null)
            {
                var type = collection ?? Examples.Resolve(input.Type);
                if (type.IsValueType) throw new InvalidDataException(name);
                context.Variables.DefineVariable(name, type);
                continue;
            }
            context.Variables.Add(name, collection != null
                ? JsonSerializer.Deserialize(input.Value, collection) ?? throw new InvalidDataException(name)
                : Examples.Parse(input.Value, Examples.Resolve(input.Type)));
        }
        return context;
    }
}

public record Example(string Expression, JsonElement Result, string? Type,
    string? CompileError, string? EvaluationError, string? Tolerance, string? Operation,
    string? IndexMeaning = null);
public record CSharpResult(string? Type, string? Result, string? EvaluationError);
public record Group(Settings? Context, Example[] Examples, CSharpResult? Csharp);
public record TableRow(Dictionary<string, string?> Values, JsonElement Result);
public record ExampleTable(string Expression, Dictionary<string, string> Inputs, string ResultType, TableRow[] Rows);
public record Document([property: JsonPropertyName("$schema")] string? Schema,
    Dictionary<string, Group>? Groups, Dictionary<string, ExampleTable>? Tables);

public class Examples
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter<RealLiteralDataType>(allowIntegerValues: false),
            new JsonStringEnumConverter<StringComparison>(allowIntegerValues: false)
        }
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

    [Test]
    public void EveryCompilationErrorHasAnEntry()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "diagnostics.mdx");
        var headings = File.ReadLines(path).Where(line => line.StartsWith("### ", StringComparison.Ordinal))
            .Select(line => line[4..]).ToArray();
        Assert.That(headings, Is.SupersetOf(Enum.GetNames<CompileExceptionReason>()));
    }

    [Test]
    public void ErrorIndexHasOneExamplePerReasonAndRuntimeException()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Examples", "diagnostics.json");
        var document = JsonSerializer.Deserialize<Document>(File.ReadAllText(path), Json)!;
        var examples = document.Groups!.Values.SelectMany(group => group.Examples).ToArray();
        var indexed = examples.Where(item => item.IndexMeaning != null).ToArray();
        foreach (var item in indexed)
        {
            Assert.That(item.IndexMeaning, Is.Not.Null.And.Not.WhiteSpace, item.Expression);
            Assert.That(item.CompileError ?? item.EvaluationError, Is.Not.Null, item.Expression);
        }

        Assert.That(indexed.Select(item => item.CompileError).OfType<string>(),
            Is.EquivalentTo(Enum.GetNames<CompileExceptionReason>()));
        Assert.That(indexed.Select(item => item.EvaluationError).OfType<string>(),
            Is.EquivalentTo(examples.Select(item => item.EvaluationError).OfType<string>().Distinct()));
    }

    [TestCase("Alice", true)]
    [TestCase("alice", false)]
    public void BothCSharpStringLiteralsCompileTheSameComparison(string name, bool expected)
    {
        Assert.That(Quoting.Compare(name), Is.EqualTo((expected, expected)));
    }

    private static Type ExceptionType(string name) => name switch
    {
        "DivideByZeroException" => typeof(DivideByZeroException),
        "ArgumentOutOfRangeException" => typeof(ArgumentOutOfRangeException),
        "KeyNotFoundException" => typeof(KeyNotFoundException),
        "IndexOutOfRangeException" => typeof(IndexOutOfRangeException),
        "NullReferenceException" => typeof(NullReferenceException),
        "OverflowException" => typeof(OverflowException),
        _ => throw new InvalidDataException(name)
    };

    private static Dictionary<string, Group> ComparisonsByName()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Examples", "csharp.json");
        return JsonSerializer.Deserialize<Document>(File.ReadAllText(path), Json)!.Groups!;
    }

    private static IEnumerable<TestCaseData> CSharpCases() =>
        ComparisonsByName().Select(pair => new TestCaseData(pair.Key, pair.Value).SetName($"C# / {pair.Key}"));

    [TestCaseSource(nameof(CSharpCases))]
    public void CSharpComparisonResults(string key, Group group)
    {
        var expected = group.Csharp ?? throw new InvalidDataException(key);
        var context = (group.Context ?? new Settings()).Create();
        var sample = new Comparisons(name => context.Variables[name]!);
        if (expected.EvaluationError != null)
        {
            Assert.Throws(ExceptionType(expected.EvaluationError), () => sample.Evaluate(key));
            return;
        }
        var result = sample.Evaluate(key);
        var type = Resolve(expected.Type!);
        Assert.That(result, Is.TypeOf(type));
        Assert.That(result, Is.EqualTo(Parse(expected.Result!, type)));
    }

    [TestCase(true, true, 108)]
    [TestCase(true, false, 120)]
    [TestCase(false, true, 120)]
    [TestCase(false, false, 120)]
    public void DiscountTranslation(bool member, bool tea, int expected)
    {
        var group = ComparisonsByName()["discount"];
        var context = group.Context!.Create();
        var order = (Order)context.Variables["order"]!;
        context.Variables["order"] = order with
        {
            Customer = order.Customer with { IsMember = member },
            Items = tea ? ["Tea", "Coffee"] : ["Coffee"]
        };
        var sample = new Comparisons(name => context.Variables[name]!);
        var expression = context.CompileGeneric<decimal>(group.Examples.Single().Expression);
        Assert.That(sample.Evaluate("discount"), Is.EqualTo((decimal)expected));
        Assert.That(expression.Evaluate(), Is.EqualTo((decimal)expected));
    }

    private static IEnumerable<TestCaseData> Cases()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Examples");
        var files = Directory.GetFiles(root, "*.json", SearchOption.AllDirectories);
        if (files.Length == 0) throw new InvalidDataException(root);
        foreach (var file in files)
        {
            var doc = JsonSerializer.Deserialize<Document>(File.ReadAllText(file), Json)!;
            var path = Path.GetRelativePath(root, file);
            if (doc.Groups == null && doc.Tables == null || doc.Groups?.Count == 0 || doc.Tables?.Count == 0)
                throw new InvalidDataException(file);
            foreach (var (key, table) in doc.Tables ?? [])
            {
                if (table.Inputs.Count == 0 || table.Rows.Length == 0) throw new InvalidDataException(key);
                foreach (var (index, row) in table.Rows.Index())
                {
                    if (!table.Inputs.Keys.ToHashSet().SetEquals(row.Values.Keys))
                        throw new InvalidDataException($"{path} / {key} / row {index + 1} has unexpected inputs");
                    var inputs = table.Inputs.ToDictionary(pair => pair.Key,
                        pair => new Input(pair.Value, row.Values[pair.Key]));
                    var item = new Example(table.Expression, row.Result, table.ResultType, null, null, null, null);
                    yield return new TestCaseData(item, new Settings(Variables: inputs))
                        .SetName($"{path} / {key} / row {index + 1} / {table.Expression}");
                }
            }
            foreach (var (key, group) in doc.Groups ?? [])
            {
                if (group.Examples.Length == 0) throw new InvalidDataException(key);
                foreach (var item in group.Examples)
                    yield return new TestCaseData(item, group.Context)
                        .SetName($"{path} / {key} / {item.Expression}");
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
            Assert.Throws(ExceptionType(item.EvaluationError), () => compiled.Evaluate());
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

    [TestCase("Flee.FirstExpression.dll", "ShippingOutput.txt")]
    [TestCase("Flee.InstallationCheck.dll", "InstallationOutput.txt")]
    public async Task GettingStartedPrintsExpectedOutput(string program, string outputFile)
    {
        var output = await RunExample(Path.Combine(AppContext.BaseDirectory, program));
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, outputFile));
        Assert.That(output, Is.EqualTo(expected.ReplaceLineEndings()));
    }

    [TestCase("Before")]
    [TestCase("After")]
    public async Task MigrationMatchesDocumentedResults(string side)
    {
        var paths = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "MigrationRunners.txt"));
        var program = paths.Single(path => Path.GetFileName(path) == $"Flee.Migration.{side}.dll");
        TestContext.Out.WriteLine(await RunExample(program));
    }

    private static async Task<string> RunExample(string program)
    {
        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            ArgumentList = { program },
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
            throw new TimeoutException($"{program} exceeded 30 seconds. {await stderr}");
        }
        var output = await stdout;
        Assert.That(process.ExitCode, Is.Zero, await stderr);
        return output;
    }
}
