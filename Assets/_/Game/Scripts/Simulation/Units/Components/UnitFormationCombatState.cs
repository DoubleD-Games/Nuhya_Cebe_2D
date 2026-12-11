using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит общую боевую цель, последнюю известную позицию и тактическую точку формации.
    /// </summary>
    public struct UnitFormationCombatState : IComponentData
    {
        public Entity Target;
        public Entity LastKnownTarget;
        public float2 LastKnownPosition;
        public float2 TacticalDestination;
        public byte HasTarget;
        public byte HasLastKnownPosition;
        public byte HasTacticalDestination;
    }
}
