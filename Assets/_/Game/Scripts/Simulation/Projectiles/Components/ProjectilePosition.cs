using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Позиция снаряда в игровом мире.
    /// </summary>
    public struct ProjectilePosition : IComponentData
    {
        public float2 Value;
    }
}