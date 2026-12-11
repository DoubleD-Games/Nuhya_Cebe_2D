using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит общую боевую цель, последнюю известную позицию и состояние поиска формации.
    /// </summary>
    public struct UnitFormationCombatState : IComponentData
    {
        public Entity Target;
        public Entity LastKnownTarget;

        public float2 LastKnownPosition;
        public float2 TacticalDestination;
        public float2 SearchDestination;

        public float SearchElapsed;
        public float SearchRadius;

        public int SearchWaypointIndex;

        public byte HasTarget;
        public byte HasLastKnownPosition;
        public byte HasTacticalDestination;
        public byte IsSearching;
        public byte HasSearchDestination;
    }
}
