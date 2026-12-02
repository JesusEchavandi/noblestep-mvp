namespace NobleStep.Domain.Inventory;

public static class InventoryAdjustment
{
    public static int AvailableAfterCount(int physical, int reserved)
    {
        if (physical < 0 || reserved < 0 || physical < reserved)
            throw new ArgumentException("El conteo físico no puede ser inferior a las reservas comprometidas.");
        return checked(physical - reserved);
    }
}
