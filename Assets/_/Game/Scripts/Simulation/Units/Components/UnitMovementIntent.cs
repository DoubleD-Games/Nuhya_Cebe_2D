using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит намерение движения до выбора итогового направления юнита.
    /// </summary>
    public struct UnitMovementIntent : IComponentData
    {
        public const byte PriorityNone = 0;
        public const byte PriorityCombat = 1;
        public const byte PriorityPlayerOrder = 2;
        public const byte PriorityHold = 3;

        public float2 Direction;
        public float DesiredDistance;
        public byte Priority;

        // Параметры движения, переданные исполнителем маршрута.
        public byte HasPlannedMovement;
        public int PlannedGear;
        public float PlannedSteeringAngle;
        public float PlannedSpeed;
    }
}
