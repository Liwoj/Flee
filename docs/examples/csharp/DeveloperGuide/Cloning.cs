using Flee.PublicTypes;

namespace FormulaExamples;

public static class Cloning
{
    public static (int, int) Shared()
    {
        #region Shared
        var context = new ExpressionContext();
        context.Variables["quantity"] = 2;
        var first = context.CompileGeneric<int>("quantity * 10");
        var second = context.CompileGeneric<int>("quantity * 20");

        context.Variables["quantity"] = 5;
        int a = first.Evaluate();  // 50
        int b = second.Evaluate(); // 100
        #endregion
        return (a, b);
    }

    public static (int, int) CopyContext()
    {
        #region CopyContext
        var context = new ExpressionContext();
        context.Variables["quantity"] = 2;
        var copy = context.Clone();
        copy.Options.Checked = true;
        copy.Variables["quantity"] = 5;

        var first = context.CompileGeneric<int>("quantity * 10");
        var second = copy.CompileGeneric<int>(first.Text);
        #endregion
        return (first.Evaluate(), second.Evaluate());
    }

    public static (int, int) CopyExpression()
    {
        #region CopyExpression
        var context = new ExpressionContext();
        context.Variables["quantity"] = 2;
        var original = context.CompileGeneric<int>("quantity * 10");

        var copy = (IGenericExpression<int>)original.Clone();
        copy.Context.Variables["quantity"] = 5;
        #endregion
        return (original.Evaluate(), copy.Evaluate());
    }

    public static (object, object) CopyDynamic()
    {
        #region Dynamic
        var context = new ExpressionContext();
        context.Variables["quantity"] = 2;
        var original = context.CompileDynamic("quantity * 10");
        var copy = (IDynamicExpression)original.Clone();
        copy.Context.Variables["quantity"] = 5;
        #endregion
        return (original.Evaluate(), copy.Evaluate());
    }

    #region Basket
    public sealed class Basket
    {
        public int Count { get; set; }
    }
    #endregion

    public static (int, int, int)[] Baskets()
    {
        #region Baskets
        var context = new ExpressionContext();
        var basket = new Basket { Count = 2 };
        context.Variables["basket"] = basket;
        context.Variables["extra"] = 1;

        var original = context.CompileGeneric<int>("basket.Count + extra");
        var copy = context.Clone();
        var fromCopy = copy.CompileGeneric<int>(original.Text);
        var cloned = (IGenericExpression<int>)original.Clone();

        context.Variables["extra"] = 3;
        cloned.Context.Variables["extra"] = 5;
        basket.Count = 10;
        #endregion
        var shared = (original.Evaluate(), fromCopy.Evaluate(), cloned.Evaluate());

        #region Replace
        copy.Variables["basket"] = new Basket { Count = 20 };
        #endregion
        return [shared, (original.Evaluate(), fromCopy.Evaluate(), cloned.Evaluate())];
    }

    public static (decimal, decimal, decimal) OwnerRates()
    {
        #region Owner
        var context = new ExpressionContext(new Owners.Store { Rate = 0.10m });
        var original = context.CompileGeneric<decimal>("Rate");
        original.Owner = new Owners.Store { Rate = 0.20m };

        var copy = (IGenericExpression<decimal>)original.Clone();
        var recompiled = original.Context.Clone().CompileGeneric<decimal>("Rate");
        #endregion
        return (original.Evaluate(), copy.Evaluate(), recompiled.Evaluate());
    }

    public static (int, int, int) ReadStock()
    {
        #region Callbacks
        var context = new ExpressionContext();
        int stock = 7;
        Callbacks.BindStock(context, () => stock);
        var original = context.CompileGeneric<int>("stock");
        var fromContext = context.Clone().CompileGeneric<int>("stock");
        var copy = (IGenericExpression<int>)original.Clone();
        stock = 12;
        #endregion
        return (original.Evaluate(), fromContext.Evaluate(), copy.Evaluate());
    }

    public static ((int, int, int)[] Steps, int Original, int Rebound, int OriginalAfter, int CopyAfter) Totals()
    {
        #region Totals
        var context = new ExpressionContext();
        context.Variables["units"] = 2;
        var subtotal = context.CompileGeneric<int>("units * 12");
        context.Variables["subtotal"] = subtotal;

        var total = context.CompileGeneric<int>("subtotal + 5");
        var copy = (IGenericExpression<int>)total.Clone();
        #endregion
        (int, int, int) Read() =>
            ((int)copy.Context.Variables["units"], total.Evaluate(), copy.Evaluate());
        var initial = Read();
        #region CopyUnits
        copy.Context.Variables["units"] = 3;
        #endregion
        var changedCopy = Read();
        #region ChangeOriginal
        context.Variables["units"] = 4;
        #endregion
        var changedOriginal = Read();
        #region Rebind
        copy.Context.Variables["subtotal"] =
            copy.Context.CompileGeneric<int>(subtotal.Text);
        int rebound = copy.Evaluate();   // 41
        int original = total.Evaluate(); // 53
        #endregion
        context.Variables["units"] = 5;
        return ([initial, changedCopy, changedOriginal], original, rebound, total.Evaluate(), copy.Evaluate());
    }
}
