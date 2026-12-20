using Unity.Entities;
using Unity.Collections;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Элемент каталога боеприпасов для конкретной модели и оружейного слота.
    /// </summary>
    public struct UnitWeaponProfileAmmoData : IBufferElementData
    {
        public int DefinitionId;
        public int SlotId;
        public FixedString64Bytes AmmoId;
        public int StartingRounds;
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
