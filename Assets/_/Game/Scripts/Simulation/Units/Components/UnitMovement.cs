using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Фактическое результирующее движение юнита для систем симуляции.
    /// </summary>
    public struct UnitMovement : IComponentData
    {
        // Направление фактического перемещения, включая задний ход.
        public float2 Direction;

        // Текущая неотрицательная скорость перемещения.
        public float Speed;
    }
}
