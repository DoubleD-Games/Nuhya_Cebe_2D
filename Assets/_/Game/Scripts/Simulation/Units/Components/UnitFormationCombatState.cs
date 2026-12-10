using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит общую боевую цель и тактическую точку движения формации.
    /// </summary>
    public struct UnitFormationCombatState : IComponentData
    {
        public Entity Target;
        public float2 LastKnownPosition;
        public float2 TacticalDestination;
        public byte HasTarget;
        public byte HasTacticalDestination;
    }
}
