using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит состояние маршрута отдельно от физического состояния машины.
    /// </summary>
    public struct UnitMovementPlanState : IComponentData
    {
        public uint ProcessedOrderRevision;
        public UnitMovementPlanStatus Status;
        public int ExpandedNodeCount;
        public int CurrentWaypointIndex;
        public float2 PlannedDestination;
        public float2 StartPosition;
        public float2 StartHeading;
    }
}