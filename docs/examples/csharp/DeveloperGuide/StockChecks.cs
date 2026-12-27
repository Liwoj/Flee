using System.Collections.Generic;

public static class StockChecks
{
    public static IEnumerable<bool> Run(IEnumerable<(int Available, int Requested)> orders)
    {
        var inventory = new Inventory();
        foreach (var order in orders)
        {
            yield return inventory.CanShip(order.Available, order.Requested);
        }
    }
}
