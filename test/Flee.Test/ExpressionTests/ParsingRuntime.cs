using System;
using System.IO;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

internal static class ParsingRuntime
{
    internal static object CreateParser(string input = "")
    {
        object parser = Create("StackParser", new StringReader(input));
        object tokenizer = Property(parser, "Tokenizer")!;
        Type patternType = ParsingType("TokenPattern+PatternType");
        object literal = Enum.Parse(patternType, "STRING");
        int id = 1;
        foreach (string token in new[] { "a", "b", "c" })
        {
            Invoke(tokenizer, "AddPattern", Create("TokenPattern", id++, token, literal, token), true);
        }

        return parser;
    }

    internal static Type ParsingType(string name) =>
        typeof(ExpressionContext).Assembly.GetType("Flee.Parsing." + name, true)!;

    internal static object Create(string name, params object[] args) =>
        Activator.CreateInstance(ParsingType(name), args)!;

    internal static object? Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method)!.Invoke(target, args);

    internal static object? Property(object target, string name) =>
        target.GetType().GetProperty(name)!.GetValue(target);

    internal static Exception AssertParsingError(Action action, string exceptionType, string errorType)
    {
        Exception error = Assert.Throws<TargetInvocationException>(action)!.InnerException!;
        Assert.That(error, Is.TypeOf(ParsingType(exceptionType)));
        Assert.That(Property(error, "Type")!.ToString(), Is.EqualTo(errorType));
        return error;
    }
}
