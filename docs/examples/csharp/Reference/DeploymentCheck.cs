using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using Flee.PublicTypes;

public static class DeploymentCheck
{
    #region Identity
    public static (string? Name, string? Framework) IdentifyAssembly()
    {
        var assembly = typeof(ExpressionContext).Assembly;
        return (assembly.FullName,
            assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName);
    }
    #endregion

    #region Verify
    public sealed class Order
    {
        public int Quantity { get; init; }
    }

    public static void Verify()
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            throw new PlatformNotSupportedException("FleeNext requires dynamic code generation.");
        }

        var context = new ExpressionContext();
        // Even with optional assembly emission disabled, compilation creates a DynamicMethod.
        context.Options.EmitToAssembly = false;
        context.Options.ParseCulture = CultureInfo.InvariantCulture;
        context.Imports.AddType(typeof(Math));
        context.Variables["order"] = new Order { Quantity = 3 };

        // IL2026 with trim analysis. The trimmed entry points preserve the Quantity getter and Math.Round overload.
        var total = context.CompileDynamic("round(order.Quantity * 12.50m, 2)");
        if (total.Evaluate() is not decimal first || first != 37.50m)
        {
            throw new InvalidOperationException("Expected 37.50 as a Decimal.");
        }

        context.Variables["order"] = new Order { Quantity = 5 };
        if (total.Evaluate() is not decimal second || second != 62.50m)
        {
            throw new InvalidOperationException("Expected 62.50 as a Decimal.");
        }
    }
    #endregion
}
