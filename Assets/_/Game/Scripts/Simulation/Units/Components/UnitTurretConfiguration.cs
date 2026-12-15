using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Параметры поворота башни в симуляции.
    /// </summary>
    public struct UnitTurretConfiguration : IComponentData
    {
        // Максимальная угловая скорость башни в радианах в секунду.
        public float MaxTurnSpeed;
    }
}
