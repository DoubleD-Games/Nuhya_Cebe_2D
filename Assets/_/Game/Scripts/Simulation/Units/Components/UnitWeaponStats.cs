
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Характеристики оружия юнита.
    /// </summary>
    public struct UnitWeaponStats : IComponentData
    {
        public float Damage;
        public float Range;
        public float ReloadTime;
        public float ProjectileSpeed;

        public int ProjectileType;

        public float MaxLifetime;
        public float MaxTravelDistance;

        public float SpreadAngleDegrees;

        public float ExplosionRadius;
        public float FuseDelay;

        public float GravityScale;
    }
}
