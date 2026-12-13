namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Состояние построения маршрута колёсной техники.
    /// </summary>
    public enum UnitMovementPlanStatus : byte
    {
        Idle = 0,
        Requested = 1,
        Planned = 2,
        Failed = 3
    }
}