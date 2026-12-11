namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Тактическая роль юнита внутри подразделения.
    /// </summary>
    public enum UnitRole : byte
    {
        Armor = 0,
        Infantry = 1,
        InfantryFightingVehicle = 2,
        Recon = 3,
        FireSupport = 4,
        Support = 5
    }
}