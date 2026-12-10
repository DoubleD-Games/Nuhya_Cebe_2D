
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    // Параметры движения юнита.
    public struct UnitMovement : IComponentData
    {
        // Нормализованное направление движения.
        public float2 Direction;

        // Скорость движения.
        public float Speed;
    }
}
