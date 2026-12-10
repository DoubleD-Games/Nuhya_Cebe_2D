using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Постоянное направление полёта снаряда.
    /// </summary>
    public struct ProjectileDirection : IComponentData
    {
        public float2 Value;
    }
}
