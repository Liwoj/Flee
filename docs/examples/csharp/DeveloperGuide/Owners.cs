using Flee.PublicTypes;

namespace FormulaExamples;

public static class Owners
{
    #region Store
    public class Store
    {
        public virtual decimal Rate { get; set; } = 0.10m;
        public decimal Discount(decimal amount) => amount * Rate;
    }

    public sealed record Product(decimal Price);
    #endregion

    #region Access
    public sealed class StoreRates
    {
        public decimal Rate => 0.10m;
        private decimal PrivateRate => 0.20m;

        [ExpressionOwnerMemberAccess(false)]
        public decimal InternalRate => 0.25m;

        [ExpressionOwnerMemberAccess(true)]
        private decimal SpecialRate => 0.15m;
    }
    #endregion

    public static (decimal Named, decimal Implicit) Compare()
    {
        var store = new Store();
        #region Named
        var named = new ExpressionContext();
        named.Variables["store"] = store;
        named.Variables["price"] = 80m;
        var explicitPrice = named.CompileGeneric<decimal>("price * (1m - store.Rate)");
        #endregion

        #region Implicit
        var context = new ExpressionContext(store);
        context.Variables["price"] = 80m;
        var ownerPrice = context.CompileGeneric<decimal>("price * (1m - Rate)");
        #endregion
        return (explicitPrice.Evaluate(), ownerPrice.Evaluate());
    }

    public static (decimal First, decimal Updated, decimal Replaced, decimal Other) Quote()
    {
        #region Quote
        var store = new Store();
        var context = new ExpressionContext(store);
        context.Variables["item"] = new Product(80m);

        var price = context.CompileGeneric<decimal>("item.Price * (1m - Rate)");
        var other = context.CompileGeneric<decimal>("item.Price - Discount(item.Price)");
        decimal first = price.Evaluate(); // 72
        #endregion

        #region Update
        store.Rate = 0.15m;
        decimal updated = price.Evaluate(); // 68
        #endregion

        #region Replace
        price.Owner = new Store { Rate = 0.20m };
        decimal replaced = price.Evaluate(); // 64
        decimal original = other.Evaluate(); // 68
        #endregion
        return (first, updated, replaced, original);
    }

    #region SmallOwner
    public sealed class PricingContext
    {
        public decimal DiscountRate { get; init; }
        public decimal Discount(decimal amount) => amount * DiscountRate;
    }
    #endregion
}
