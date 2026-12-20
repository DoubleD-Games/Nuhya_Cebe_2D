using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Игровые характеристики одного профиля, перенесённые в ECS.
    /// В буфере нет ссылок на ScriptableObject: только blittable-значения.
    /// </summary>
    public struct UnitDefinitionData : IBufferElementData
    {
        public int DefinitionId;
        public UnitRole Role;
        public int VisualProfileId;
        public float MaxHealth;
        public float DetectionRange;
        public UnitMovementConfiguration Movement;
        public float WeaponDamage;
        public byte WeaponRequireStationary;
        public float WeaponMinRange;
        public float WeaponRange;
        public float WeaponReloadTime;
        public float WeaponProjectileSpeed;
        public int WeaponProjectileType;
        public float WeaponMaxLifetime;
        public float WeaponMaxTravelDistance;
        public float WeaponSpreadAngleRadians;
        public float WeaponExplosionRadius;
        public float WeaponFuseDelay;
        public ProjectileImpactBehavior WeaponImpactBehavior;
        public float WeaponHitRadius;
        public byte WeaponDetonateOnMiss;
        public byte WeaponUseBurstFire;
        public int WeaponBurstSizeMin;
        public int WeaponBurstSizeMax;
        public float WeaponBurstShotInterval;
        public float WeaponBurstPauseMin;
        public float WeaponBurstPauseMax;
        public float WeaponShortBurstPauseMaxFactor;
    }
}