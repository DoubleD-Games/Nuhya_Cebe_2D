using Unity.Entities;
using Unity.Mathematics;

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
        public float Range;
        public float ReloadTime;
        public float ProjectileSpeed;
        public int ProjectileType;
        public float MaxLifetime;
        public float MaxTravelDistance;
        public float SpreadAngleRadians;
        public float ExplosionRadius;
        public float FuseDelay;
        public float GravityScale;
    }
}
