using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using Flee.CalcEngine.PublicTypes;
using Flee.PublicTypes;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var json = new JsonSerializerOptions(JsonSerializerOptions.Strict) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var guide = JsonSerializer.Deserialize<Guide>(
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "migration.json")), json)!;
if (guide.From != "Flee 2.0.0" || guide.To != "FleeNext 2.0.1" || guide.Groups.Count == 0)
{
    throw new InvalidDataException("Unexpected migration guide.");
}

#if UPSTREAM
const bool upstream = true;
#else
const bool upstream = false;
#endif

var assembly = typeof(ExpressionContext).Assembly;
var framework = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
var expectedFramework = upstream ? ".NETCoreApp,Version=v6.0" : ".NETCoreApp,Version=v10.0";
if (framework != expectedFramework || assembly.GetName().Name != "Flee" ||
    assembly.GetName().Version != new Version(1, 0, 0, 0))
{
    throw new InvalidOperationException($"Unexpected assembly {assembly.FullName} ({framework}).");
}

var count = 0;
foreach (var (name, group) in guide.Groups)
{
    if (group.Examples.Length == 0)
    {
        throw new InvalidDataException(name);
    }

    foreach (var example in group.Examples)
    {
        var actual = Observe(group, example);
        var expected = upstream ? example.Before : example.After;
        if (actual != expected)
        {
            Console.Error.WriteLine($"{name} / {example.Expression}: expected {expected}, got {actual}");
            Environment.ExitCode = 1;
        }
        count++;
    }
}
Console.WriteLine($"{(upstream ? guide.From : guide.To)}: {count} examples ({framework}).");

static Outcome Observe(Group group, Example example)
{
    var context = new ExpressionContext();
    context.Options.ParseCulture = CultureInfo.InvariantCulture;
    context.Options.Checked = group.Checked;
    if (group.MathImport != null)
    {
        context.Imports.AddType(typeof(Math), group.MathImport);
    }

    foreach (var (name, input) in group.Variables ?? [])
    {
        context.Variables[name] = input.Type switch
        {
            "Byte" => byte.Parse(input.Value),
            "UInt16" => ushort.Parse(input.Value),
            "UInt32" => uint.Parse(input.Value),
            "Int32" => int.Parse(input.Value),
            "Char" => char.Parse(input.Value),
            "DayOfWeek" => Enum.Parse<DayOfWeek>(input.Value),
            "Priority" => Enum.Parse<Priority>(input.Value),
            _ => throw new InvalidDataException(input.Type)
        };
    }

    var stage = "Compile";
    try
    {
        var variables = context.Variables;
        switch (example.Action)
        {
            case null:
                var compiled = context.CompileDynamic(example.Expression);
                stage = "Evaluate";
                return Value(compiled.Evaluate());
            case "byte":
                var power = context.CompileGeneric<byte>(example.Expression);
                stage = "Evaluate";
                return Value(power.Evaluate());
            case "default":
                variables.DefineVariable("count", typeof(int));
                return Value(variables["count"]);
            case "assign":
            case "replace":
                variables.DefineVariable("count", typeof(int));
                var original = context.CompileGeneric<int>("count");
                stage = "Assign";
                if (example.Action == "replace")
                {
                    variables.Remove("count");
                }

                variables["count"] = 7m;
                stage = "Evaluate";
                return Value(original.Evaluate());
            case "containsPair":
            case "removePair":
                ICollection<KeyValuePair<string, object>> pairs = variables;
                var stale = new KeyValuePair<string, object>("count", 8);
                return Value(example.Action == "containsPair" ? pairs.Contains(stale) : pairs.Remove(stale));
            case "simple":
                stage = "Register";
                new SimpleCalcEngine().AddGeneric<int>("a", "1 +");
                break;
            case "batch":
                stage = "Collect";
                new CalculationEngine().CreateBatchLoader().Add("a", "1 +", context);
                break;
            case "cycle":
                stage = "Register";
                new CalculationEngine().Add("a", "a + 1m", context);
                break;
            case "nullRoots":
                stage = "Recalculate";
                new CalculationEngine().Recalculate(null!);
                break;
            case "nullContext":
                stage = "Assign";
                var engine = new SimpleCalcEngine { Context = null! };
                stage = "Register";
                engine.AddGeneric<int>("a", "1 + 2");
                break;
            default:
                throw new InvalidDataException(example.Action);
        }
        return new Outcome("Success");
    }
    catch (ExpressionCompileException e)
    {
        return new Outcome(Error: e.Reason.ToString(), Stage: stage);
    }
    catch (Exception e)
    {
        return new Outcome(Error: e.GetType().Name, Stage: stage);
    }
}

static Outcome Value(object? value)
{
    var result = value switch
    {
        null => "null",
        char ch => $"U+{(int)ch:X4}",
        bool flag => flag ? "true" : "false",
        _ => value.ToString()
    };
    return new Outcome(result, value?.GetType().Name);
}

public enum Priority : uint { Low = 1, High = uint.MaxValue }
record Guide(string From, string To, Dictionary<string, Group> Groups);
record Group(Example[] Examples, Dictionary<string, Input>? Variables = null, bool Checked = false, string? MathImport = null);
record Input(string Type, string Value);
record Example(string Expression, Outcome Before, Outcome After, int[]? Issues = null,
    string[]? Commits = null, string? Action = null);
record Outcome(string? Result = null, string? Type = null, string? Error = null, string? Stage = null);
