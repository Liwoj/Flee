using System.Globalization;
using Flee.PublicTypes;

// In production, this formula could come from a trusted database.
var formula = "3.00m + weight * 1.25m";

var context = new ExpressionContext();
context.Options.ParseCulture = CultureInfo.InvariantCulture;

// Register weight before compilation so FleeNext can resolve its name and type.
context.Variables["weight"] = 2m;

// Compile the formula once for the current shipping rate.
var cost = context.CompileGeneric<decimal>(formula);

// Quote a 2 kg parcel.
Console.WriteLine(cost.Evaluate());

// Reuse the compiled formula for a 4 kg parcel.
context.Variables["weight"] = 4m;
Console.WriteLine(cost.Evaluate());
