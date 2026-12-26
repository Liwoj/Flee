using Flee.PublicTypes;

namespace FormulaExamples.Loyalty;

#region Customers
public record Customer(int LoyaltyPoints);
public record PremiumCustomer(int LoyaltyPoints) : Customer(LoyaltyPoints);
#endregion

public static class VariableExamples
{
    public static (bool First, bool Second) CheckCustomers()
    {
        #region CheckCustomers
        var context = new ExpressionContext();
        context.Variables.DefineVariable("customer", typeof(Customer));
        var eligible = context.CompileGeneric<bool>("customer.LoyaltyPoints >= 100");

        context.Variables["customer"] = new PremiumCustomer(120);
        bool first = eligible.Evaluate();  // true

        context.Variables["customer"] = new Customer(50);
        bool second = eligible.Evaluate(); // false
        #endregion
        return (first, second);
    }

    public static (int Present, int Missing) ReadQuantity()
    {
        #region Nullable
        var context = new ExpressionContext();
        context.Variables.DefineVariable("quantity", typeof(int?));
        var count = context.CompileGeneric<int>("quantity.GetValueOrDefault()");

        context.Variables["quantity"] = 4;
        int present = count.Evaluate(); // 4

        context.Variables["quantity"] = null!;
        int missing = count.Evaluate(); // 0
        #endregion
        return (present, missing);
    }

    public static int RemoveInput()
    {
        #region Remove
        var context = new ExpressionContext();
        context.Variables["quantity"] = 7;
        var expression = context.CompileGeneric<int>("quantity");

        context.Variables.Remove("quantity");
        int result = expression.Evaluate(); // 0 without a value resolver
        #endregion
        return result;
    }
}
