using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит текущее и максимальное здоровье юнита.
    /// </summary>
    public struct UnitHealth : IComponentData
    {
        public float Current;
        public float Max;
    }
}