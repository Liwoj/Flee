using System;
using System.Globalization;
using Flee.PublicTypes;

var context = new ExpressionContext();
context.Options.ParseCulture = CultureInfo.InvariantCulture;
context.Imports.ImportBuiltinTypes();
if (context.CompileGeneric<int>("int.MaxValue").Evaluate() != 2147483647)
{
    throw new InvalidOperationException("Incorrect value for int.MaxValue.");
}

if (context.CompileGeneric<int>("int.PopCount(42)").Evaluate() != 3)
{
    throw new InvalidOperationException("Incorrect result for int.PopCount(42).");
}

Console.WriteLine("Trimmed built-in import checks passed.");
