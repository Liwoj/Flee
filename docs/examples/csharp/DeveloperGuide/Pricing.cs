using Flee.PublicTypes;

namespace FormulaExamples;

public sealed class Pricing
{
    [ExpressionOwnerMemberAccess(false)]
    public decimal InternalCost() => 8m;

    public decimal ListPrice() => 12m;
}
