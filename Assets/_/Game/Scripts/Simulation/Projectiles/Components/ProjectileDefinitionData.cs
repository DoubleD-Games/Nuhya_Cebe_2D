using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Элемент ECS-каталога конфигураций боеприпасов.
    /// </summary>
    public struct ProjectileDefinitionData : IBufferElementData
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