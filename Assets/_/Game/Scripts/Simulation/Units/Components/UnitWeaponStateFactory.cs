using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Создаёт встроенную установку из игрового профиля, если у модели нет визуального списка установок.
    /// </summary>
    public static class UnitWeaponStateFactory
    {
        public const int DefinitionWeaponSlotId = -1;

        public static UnitWeaponState CreateFromDefinition(in UnitDefinitionData definition, float initialAngleRadians)
        {
            UnitWeaponState state = default;
            ApplyDefinition(ref state, definition);
            state.SlotId = DefinitionWeaponSlotId;
            state.ParentPart = UnitWeaponParentPart.Body;
            state.CurrentAngleRadians = initialAngleRadians;
            state.DesiredAngleRadians = initialAngleRadians;
            state.Target = Entity.Null;
            state.CooldownRemaining = 0f;
            state.ShotSequence = 0;
            state.BurstShotsRemaining = 0;
            state.BurstShotsTotal = 0;
            return state;
        }

        public static void ApplyDefinition(ref UnitWeaponState state, in UnitDefinitionData definition)
        {
            byte previousBurstMode = state.UseBurstFire;
            state.Damage = definition.WeaponDamage;
            state.RequireStationary = definition.WeaponRequireStationary;
            state.MinRange = definition.WeaponMinRange;
            state.Range = definition.WeaponRange;
            state.ReloadTime = definition.WeaponReloadTime;
            state.ProjectileSpeed = definition.WeaponProjectileSpeed;
            state.ProjectileType = definition.WeaponProjectileType;
            state.MaxLifetime = definition.WeaponMaxLifetime;
            state.MaxTravelDistance = definition.WeaponMaxTravelDistance;
            state.SpreadAngleRadians = definition.WeaponSpreadAngleRadians;
            state.ExplosionRadius = definition.WeaponExplosionRadius;
            state.FuseDelay = definition.WeaponFuseDelay;
            state.ImpactBehavior = definition.WeaponImpactBehavior;
            state.HitRadius = definition.WeaponHitRadius;
            state.DetonateOnMiss = definition.WeaponDetonateOnMiss;
            state.UseBurstFire = definition.WeaponUseBurstFire;
            state.BurstSizeMin = definition.WeaponBurstSizeMin;
            state.BurstSizeMax = definition.WeaponBurstSizeMax;
            state.BurstShotInterval = definition.WeaponBurstShotInterval;
            state.BurstPauseMin = definition.WeaponBurstPauseMin;
            state.BurstPauseMax = definition.WeaponBurstPauseMax;
            state.ShortBurstPauseMaxFactor = definition.WeaponShortBurstPauseMaxFactor;

            if (previousBurstMode != state.UseBurstFire)
            {
                state.BurstShotsRemaining = 0;
                state.BurstShotsTotal = 0;
                state.CooldownRemaining = 0f;
            }
        }
    }
}