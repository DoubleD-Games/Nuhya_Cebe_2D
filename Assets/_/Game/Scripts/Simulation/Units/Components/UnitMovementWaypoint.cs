using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Одна кинематически достижимая точка маршрута колёсной машины.
    /// </summary>
    public struct UnitMovementWaypoint : IBufferElementData
    {
        public float2 Position;
        public float2 Heading;
        public int Gear;
        public float SteeringAngle;
    }
}