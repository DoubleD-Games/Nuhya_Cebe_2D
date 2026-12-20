using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Боеприпас, доступный конкретной оружейной установке юнита.
    /// </summary>
    public struct UnitWeaponAmmoState : IBufferElementData
    {
        public int SlotId;
        public WeaponAmmoTargetMask TargetMask;
        public float Damage;
        public float ProjectileSpeed;
        public int ProjectileType;
        public float MaxLifetime;
        public float MaxTravelDistance;
        public float SpreadAngleRadians;
        public float ExplosionRadius;
        public float FuseDelay;
        public ProjectileImpactBehavior ImpactBehavior;
        public float HitRadius;
        public byte DetonateOnMiss;
    }
}
