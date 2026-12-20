using Unity.Entities;
using Unity.Mathematics;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Конфигурация и изменяемое состояние одной оружейной установки юнита.
    /// </summary>
    public struct UnitWeaponState : IBufferElementData
    {
        public int SlotId;
        public UnitWeaponParentPart ParentPart;
        public float2 MountOffset;
        public float RotationOffsetRadians;
        public byte HasSeparateMount;
        public byte AimIndependently;
        public float TurnSpeedRadiansPerSecond;
        public float CurrentAngleRadians;
        public float DesiredAngleRadians;
        public Entity Target;
        public float CooldownRemaining;
        public uint ShotSequence;

        // Общие характеристики установки.
        public float Damage;
        public int TargetPriority;
        public byte RequireStationary;
        public float MinRange;
        public float Range;
        public float ReloadTime;

        // Совместимые поля текущего/резервного боеприпаса.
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

        // Вместимость и диапазон боеприпасов конкретной установки.
        public int AmmoCapacity;
        public int AmmoStartIndex;
        public int AmmoCount;
        public int SelectedAmmoIndex;
        public int ManualAmmoIndex;

        public byte UseBurstFire;
        public int BurstSizeMin;
        public int BurstSizeMax;
        public float BurstShotInterval;
        public float BurstPauseMin;
        public float BurstPauseMax;
        public float ShortBurstPauseMaxFactor;
        public int BurstShotsRemaining;
        public int BurstShotsTotal;
    }
}
