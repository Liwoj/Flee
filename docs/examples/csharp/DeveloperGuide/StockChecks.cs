public static class StockChecks
{
    public static bool[] Run()
    {
        var inventory = new Inventory();
        return new[]
        {
            inventory.CanShip(9, 7),
            inventory.CanShip(5, 7),
            inventory.CanShip(5, 3)
        };
    }
}
