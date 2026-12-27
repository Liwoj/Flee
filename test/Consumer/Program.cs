using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Flee.PublicTypes;

internal static class Program
{
    private static void Main()
    {
        Console.WriteLine(RuntimeInformation.FrameworkDescription);
        var library = typeof(ExpressionContext).Assembly;
        if (library.Location != System.IO.Path.Combine(AppContext.BaseDirectory, "Flee.dll"))
        {
            throw new InvalidOperationException("Unexpected Flee.dll location.");
        }

        var context = new ExpressionContext();
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Variables["price"] = 12.50m;
        context.Variables["quantity"] = 3;
        var total = context.CompileGeneric<decimal>("price * quantity");
        if (total.Evaluate() != 37.50m)
        {
            throw new InvalidOperationException("Incorrect initial total.");
        }

        context.Variables["quantity"] = 5;
        if (total.Evaluate() != 62.50m)
        {
            throw new InvalidOperationException("Incorrect total after updating quantity.");
        }
    }
}
