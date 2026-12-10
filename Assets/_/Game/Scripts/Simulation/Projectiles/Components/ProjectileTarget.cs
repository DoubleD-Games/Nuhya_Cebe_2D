using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Цель, к которой движется снаряд.
    /// </summary>
    public struct ProjectileTarget : IComponentData
    {
        public Entity Value;
    }
}