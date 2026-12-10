
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// ECS-представление конфигурации боеприпаса.
    /// </summary>
    public struct ProjectileDefinitionData : IComponentData
    {
        public int Type;

        public float Damage;
        public float Speed;

        public float MaxLifetime;
        public float MaxTravelDistance;

        public float SpreadAngleDegrees;

        public float ExplosionRadius;
        public float FuseDelay;

        public float GravityScale;
    }
}
