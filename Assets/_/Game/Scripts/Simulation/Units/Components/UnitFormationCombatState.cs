using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит общую боевую цель формации.
    /// </summary>
    public struct UnitFormationCombatState : IComponentData
    {
        public Entity Target;
        public float2 LastKnownPosition;
        public byte HasTarget;
    }
}
