using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Текущее мировое направление башни.
    /// </summary>
    public struct UnitTurretState : IComponentData
    {
        public float2 Heading;
    }
}
