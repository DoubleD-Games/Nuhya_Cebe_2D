
namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Тип текущего приказа игрока.
    /// </summary>
    public enum UnitPlayerOrderType : byte
    {
        Move = 0,
        Attack = 1,
        Hold = 2,
        Retreat = 3
    }
}
