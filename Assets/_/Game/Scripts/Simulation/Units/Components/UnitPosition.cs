
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    // Положение юнита в двумерном игровом мире.
    public struct UnitPosition : IComponentData
    {
        public float2 Value;
    }
}
