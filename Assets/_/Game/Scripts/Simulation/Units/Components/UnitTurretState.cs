using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Текущее мировое направление башни и предыдущий курс корпуса.
    /// </summary>
    public struct UnitTurretState : IComponentData
    {
        public float2 Heading;
        public float2 PreviousBodyHeading;
    }
}