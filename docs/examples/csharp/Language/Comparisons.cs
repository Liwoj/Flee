using System;

namespace FormulaExamples;

public sealed class Comparisons(Func<string, object> input)
{
    private byte mask => (byte)input("mask");
    private int n => (int)input("n");
    private Order order => (Order)input("order");

    // One expression per line. The guide reads these switch arms directly.
    public object Evaluate(string example) => example switch
    {
        "discount" => order.Customer.IsMember && order.Items.Contains("Tea") ? order.Amount * 0.9m : order.Amount,
        "powerDivision" => Math.Pow(3, 2) / 2,
        "eager" => n != 0 & 10 / n > 1,
        "lateGuard" => 10 / n > 1 && n != 0,
        "power" => 2 ^ 3,
        "division" => 7 / 2,
        "promotion" => 1U + 2,
        "complement" => ~mask,
        "precedence" => 1 | 2 ^ 3,
        "conditional" => true ? 1U : 2,
        _ => throw new ArgumentOutOfRangeException(nameof(example))
    };
}
