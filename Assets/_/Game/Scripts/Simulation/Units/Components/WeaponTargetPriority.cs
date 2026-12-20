namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Правило автоматического выбора цели отдельной оружейной установкой.
    /// </summary>
    public enum WeaponTargetPriority
    {
        Nearest = 0,
        LowestHealth = 1,
        HighestHealth = 2
    }
}