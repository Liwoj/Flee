using System;
using System.Globalization;
using Flee.PublicTypes;

var context = new ExpressionContext();
context.Options.ParseCulture = CultureInfo.InvariantCulture;
if (context.CompileGeneric<long>("cast(42, long)").Evaluate() != 42L)
    throw new InvalidOperationException("Incorrect cast without built-in imports.");

if (context.CompileGeneric<int>("40 + 2").Evaluate() != 42)
    throw new InvalidOperationException("Incorrect sum.");
if (context.CompileGeneric<int>("50 - 6 - 2").Evaluate() != 42)
    throw new InvalidOperationException("Incorrect subtraction order.");
if (context.CompileGeneric<int>("2 * 3 ^ 2").Evaluate() != 18)
    throw new InvalidOperationException("Incorrect multiplication or power.");

context.Variables["x"] = 42;
if (context.CompileGeneric<int>("-x").Evaluate() != -42)
    throw new InvalidOperationException("Incorrect variable negation.");
if (!context.CompileGeneric<bool>("false or (not false and (1 << 2 = 4)) xor false").Evaluate())
    throw new InvalidOperationException("Incorrect logical expression.");

Console.WriteLine("Trimmed operator checks passed.");
