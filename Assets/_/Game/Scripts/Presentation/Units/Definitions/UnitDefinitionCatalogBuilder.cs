using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Units;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Преобразует редактируемые игровые профили в данные, совместимые с ECS и Burst.
    /// </summary>
    public static class UnitDefinitionCatalogBuilder
    {
        public static void Build(UnitDefinition[] definitions, out List<UnitDefinitionData> catalog)
        {
            catalog = new List<UnitDefinitionData>();
            if (definitions == null)
                return;

            var usedIds = new HashSet<int>();
            for (int i = 0; i < definitions.Length; i++)
            {
                UnitDefinition definition = definitions[i];
                if (definition == null)
                    continue;

                if (!usedIds.Add(definition.DefinitionId))
                {
                    UnityEngine.Debug.LogError(
                        $"В каталоге игровых профилей обнаружен повторяющийся DefinitionId: {definition.DefinitionId}.",
                        definition);
                    continue;
                }

                WeaponDefinition weapon = definition.DefaultWeapon;
                if (weapon == null && definition.WeaponAssignments != null)
                {
                    for (int assignmentIndex = 0;
                         assignmentIndex < definition.WeaponAssignments.Length;
                         assignmentIndex++)
                    {
                        UnitWeaponAssignment assignment = definition.WeaponAssignments[assignmentIndex];
                        if (assignment != null && assignment.Weapon != null)
                        {
                            weapon = assignment.Weapon;
                            break;
                        }
                    }
                }

                if (weapon == null)
                {
                    UnityEngine.Debug.LogError(
                        $"Для игрового профиля «{definition.name}» не назначено ни одного профиля оружия.",
                        definition);
                    continue;
                }

                ProjectileDefinition projectile = weapon.ProjectileDefinition;
                if (projectile == null)
                {
                    UnityEngine.Debug.LogError(
                        $"Для оружия «{weapon.name}» игрового профиля «{definition.name}» не назначен профиль боеприпаса.",
                        weapon);
                    continue;
                }

                catalog.Add(new UnitDefinitionData
                {
                    DefinitionId = definition.DefinitionId,
                    Role = definition.Role,
                    VisualProfileId = definition.VisualProfileId,
                    MaxHealth = math.max(1f, definition.MaxHealth),
                    DetectionRange = math.max(0f, definition.DetectionRange),
                    Movement = new UnitMovementConfiguration
                    {
                        Type = definition.MovementType,
                        MaxForwardSpeed = math.max(0f, definition.MaxForwardSpeed),
                        MaxReverseSpeed = math.max(0f, definition.MaxReverseSpeed),
                        Acceleration = math.max(0f, definition.Acceleration),
                        Braking = math.max(0f, definition.Braking),
                        MaxTurnRate = math.radians(math.max(0f, definition.MaxTurnRateDegrees)),
                        MinTurnRadius = math.max(0f, definition.MinTurnRadius),
                        WheelBase = math.max(0f, definition.WheelBase),
                        MaxSteeringAngle = math.radians(math.clamp(definition.MaxSteeringAngleDegrees, 0f, 89f)),
                        CanPivotTurn = (byte)(definition.CanPivotTurn ? 1 : 0)
                    },
                    WeaponDamage = math.max(0f, weapon.Damage),
                    WeaponRequireStationary = (byte)(weapon.RequireStationary ? 1 : 0),
                    WeaponMinRange = math.clamp(weapon.MinRange, 0f, math.max(0f, weapon.Range)),
                    WeaponRange = math.max(0f, weapon.Range),
                    WeaponReloadTime = math.max(0.01f, weapon.ReloadTime),
                    WeaponProjectileSpeed = math.max(0f, projectile.Speed),
                    WeaponProjectileType = (int)projectile.Type,
                    WeaponMaxLifetime = math.max(0f, projectile.MaxLifetime),
                    WeaponMaxTravelDistance = math.max(0f, projectile.MaxTravelDistance),
                    WeaponSpreadAngleRadians = math.radians(math.clamp(projectile.SpreadAngleDegrees, 0f, 180f)),
                    WeaponExplosionRadius = math.max(0f, projectile.ExplosionRadius),
                    WeaponFuseDelay = math.max(0f, projectile.FuseDelay),
                    WeaponImpactBehavior = projectile.ImpactBehavior,
                    WeaponHitRadius = math.max(0.01f, projectile.HitRadius),
                    WeaponDetonateOnMiss = (byte)(projectile.DetonateOnMiss ? 1 : 0),
                    WeaponUseBurstFire = (byte)(weapon.UseBurstFire ? 1 : 0),
                    WeaponBurstSizeMin = math.clamp(weapon.BurstSizeMin, 2, 10),
                    WeaponBurstSizeMax = math.clamp(weapon.BurstSizeMax, math.clamp(weapon.BurstSizeMin, 2, 10), 10),
                    WeaponBurstShotInterval = math.max(0.01f, weapon.BurstShotInterval),
                    WeaponBurstPauseMin = math.max(0f, weapon.BurstPauseMin),
                    WeaponBurstPauseMax = math.max(math.max(0f, weapon.BurstPauseMin), weapon.BurstPauseMax),
                    WeaponShortBurstPauseMaxFactor = math.clamp(weapon.ShortBurstPauseMaxFactor, 0f, 1f)
                });
            }
        }
    }
}