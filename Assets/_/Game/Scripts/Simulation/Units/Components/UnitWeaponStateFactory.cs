using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Создаёт встроенную установку и резервный вариант боеприпаса из игрового профиля.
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
            state.AmmoStartIndex = 0;
            state.AmmoCount = 1;
            state.SelectedAmmoIndex = -1;
            state.ManualAmmoIndex = -1;
            state.BurstShotsRemaining = 0;
            state.BurstShotsTotal = 0;
            return state;
        }

        public static UnitWeaponAmmoState CreateAmmoFromDefinition(in UnitDefinitionData definition)
        {
            return new UnitWeaponAmmoState
            {
                SlotId = DefinitionWeaponSlotId,
                AmmoId = new Unity.Collections.FixedString64Bytes("default"),
                RoundsRemaining = -1,
                TargetMask = WeaponAmmoTargetMask.All,
                Damage = definition.WeaponDamage,
                ProjectileSpeed = definition.WeaponProjectileSpeed,
                ProjectileType = definition.WeaponProjectileType,
                MaxLifetime = definition.WeaponMaxLifetime,
                MaxTravelDistance = definition.WeaponMaxTravelDistance,
                SpreadAngleRadians = definition.WeaponSpreadAngleRadians,
                ExplosionRadius = definition.WeaponExplosionRadius,
                FuseDelay = definition.WeaponFuseDelay,
                ImpactBehavior = definition.WeaponImpactBehavior,
                HitRadius = definition.WeaponHitRadius,
                DetonateOnMiss = definition.WeaponDetonateOnMiss
            };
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
