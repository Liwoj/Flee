using System.Collections.Generic;

namespace FormulaExamples;

public sealed record Customer(string Name, bool IsMember);

public sealed record Order(decimal Amount, decimal Weight, Customer Customer, List<string> Items)
{
    public string this[int index] => Items[index];
}

public static class OrderFunctions
{
    public static decimal Discount(decimal amount) => amount * 0.10m;

    public static decimal ShippingCost(decimal weight) => 3.00m + weight * 1.25m;

    public static int Sum(params int[] values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }
}

public static class OrderExtensions
{
    public static decimal DiscountedAmount(this Order order) =>
        order.Customer.IsMember
            ? order.Amount - OrderFunctions.Discount(order.Amount)
            : order.Amount;
}
