using System.Globalization;
using Flee.PublicTypes;

public sealed class Inventory
{
    private readonly ExpressionContext context = new();
    private readonly IGenericExpression<bool> canShip;

    public Inventory()
    {
        context.Options.ParseCulture = CultureInfo.InvariantCulture;

        // Only the input types are known when the rule is compiled.
        context.Variables.DefineVariable("available", typeof(int));
        context.Variables.DefineVariable("requested", typeof(int));
        canShip = context.CompileGeneric<bool>(
            "requested > 0 and requested <= available");
    }

    public bool CanShip(int available, int requested)
    {
        // Supply both current values before each evaluation.
        context.Variables["available"] = available;
        context.Variables["requested"] = requested;
        return canShip.Evaluate();
    }
}
