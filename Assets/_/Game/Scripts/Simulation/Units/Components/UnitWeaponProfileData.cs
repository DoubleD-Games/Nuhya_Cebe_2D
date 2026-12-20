using Unity.Entities;
using Unity.Mathematics;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Неизменяемая конфигурация оружейной установки, перенесённая из профиля техники.
    /// </summary>
    public struct UnitWeaponProfileData : IBufferElementData
    {
        public int DefinitionId;
        public int SlotId;
        public UnitWeaponParentPart ParentPart;
        public float2 MountOffset;
        public float RotationOffsetRadians;
        public byte HasSeparateMount;
        public byte AimIndependently;
        public float TurnSpeedRadiansPerSecond;
        public float Damage;
        public int TargetPriority;
        public byte RequireStationary;
        public float MinRange;
        public float Range;
        public float ReloadTime;
        public int AmmoCapacity;
        public int AmmoStartIndex;
        public int AmmoCount;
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
        public byte UseBurstFire;
        public int BurstSizeMin;
        public int BurstSizeMax;
        public float BurstShotInterval;
        public float BurstPauseMin;
        public float BurstPauseMax;
        public float ShortBurstPauseMaxFactor;
    }
}
