using System;
using System.Reflection;
using Flee.PublicTypes;

namespace Flee.Test.ExpressionTests;

internal static class ParsingRuntime
{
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
