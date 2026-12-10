
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Характеристики созданного снаряда.
    /// </summary>
    public struct ProjectileStats : IComponentData
    {
        public float Damage;
        public float Speed;
        public int Team;

        public int Type;

        public float MaxLifetime;
        public float MaxTravelDistance;

        public float SpreadAngleDegrees;

        public float ExplosionRadius;
        public float FuseDelay;

        public float GravityScale;
    }
}
