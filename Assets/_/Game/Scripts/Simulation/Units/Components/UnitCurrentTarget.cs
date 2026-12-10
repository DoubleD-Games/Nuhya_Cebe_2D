using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит выбранную цель юнита.
    /// </summary>
    public struct UnitCurrentTarget : IComponentData
    {
        public Entity Value;
    }
}