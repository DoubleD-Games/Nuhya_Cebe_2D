using Unity.Entities;
using Unity.Mathematics;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Конфигурация и изменяемое состояние одной оружейной установки юнита.
    /// Один элемент DynamicBuffer соответствует одному SlotId.
    /// </summary>
    public struct UnitWeaponState : IBufferElementData
    {
        public int SlotId;
        public UnitWeaponParentPart ParentPart;

        // Геометрия установки относительно Pivot родительской части.
        // Для встроенного вооружения HasSeparateMount равен нулю.
        public float2 MountOffset;
        public float RotationOffsetRadians;
        public byte HasSeparateMount;

        // Параметры независимого наведения.
        public byte AimIndependently;
        public float TurnSpeedRadiansPerSecond;
        public float CurrentAngleRadians;
        public float DesiredAngleRadians;
        public Entity Target;

        // Независимое состояние стрельбы.
        public float CooldownRemaining;
        public uint ShotSequence;

        // Боевые характеристики установки.
        public float Damage;
        public int TargetPriority;
        public byte RequireStationary;
        public float MinRange;
        public float Range;
        public float ReloadTime;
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
        // Настройки очередей. Общие для любой сущности с UnitWeaponState, включая будущую пехоту.
        public byte UseBurstFire;
        public int BurstSizeMin;
        public int BurstSizeMax;
        public float BurstShotInterval;
        public float BurstPauseMin;
        public float BurstPauseMax;
        public float ShortBurstPauseMaxFactor;

        // Текущее состояние очереди конкретной установки.
        public int BurstShotsRemaining;
        public int BurstShotsTotal;
    }
}
