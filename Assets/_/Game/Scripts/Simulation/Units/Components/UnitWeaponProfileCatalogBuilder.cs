using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Собирает боевые назначения оружия из UnitDefinition и геометрию установок из визуальных профилей.
    /// </summary>
    public static class UnitWeaponProfileCatalogBuilder
    {
        public static void Build(
            UnitDefinition[] definitions,
            out List<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData> weapons,
            out List<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData> firePoints)
        {
            weapons = new List<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData>();
            firePoints = new List<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData>();

            if (definitions == null)
                return;

            HashSet<int> usedDefinitionIds = new HashSet<int>();

            for (int definitionIndex = 0; definitionIndex < definitions.Length; definitionIndex++)
            {
                UnitDefinition definition = definitions[definitionIndex];
                if (definition == null)
                    continue;

                if (!usedDefinitionIds.Add(definition.DefinitionId))
                {
                    UnityEngine.Debug.LogError($"В каталоге вооружения повторяется DefinitionId: {definition.DefinitionId}.", definition);
                    continue;
                }

                UnitVehicleVisualProfile visualProfile = definition.VisualProfile;
                if (visualProfile == null)
                {
                    UnityEngine.Debug.LogError($"Для игрового профиля «{definition.name}» не назначен визуальный профиль техники.", definition);
                    continue;
                }
                UnitWeaponVisualDefinition[] mounts = visualProfile.WeaponVisuals;
                if (mounts == null)
                    continue;

                HashSet<int> usedSlotIds = new HashSet<int>();

                for (int mountIndex = 0; mountIndex < mounts.Length; mountIndex++)
                {
                    UnitWeaponVisualDefinition mount = mounts[mountIndex];
                    if (mount == null)
                        continue;

                    string slotName = string.IsNullOrWhiteSpace(mount.SlotId)
                        ? string.Empty
                        : mount.SlotId.Trim();

                    if (slotName.Length == 0)
                    {
                        UnityEngine.Debug.LogError($"В визуальном профиле «{visualProfile.name}» у установки №{mountIndex} не задан SlotId.", visualProfile);
                        continue;
                    }

                    int slotId = GetStableId(slotName);
                    if (!usedSlotIds.Add(slotId))
                    {
                        UnityEngine.Debug.LogError($"В визуальном профиле «{visualProfile.name}» повторяется SlotId: {slotName}.", visualProfile);
                        continue;
                    }

                    WeaponDefinition weapon = FindAssignedWeapon(definition, slotName);
                    if (weapon == null)
                    {
                        UnityEngine.Debug.LogError($"Для установки «{slotName}» игрового профиля «{definition.name}» не назначен WeaponDefinition.", definition);
                        continue;
                    }

                    ProjectileDefinition projectile = weapon.ProjectileDefinition;
                    if (projectile == null)
                    {
                        UnityEngine.Debug.LogError($"Для оружия «{weapon.name}» не назначен профиль боеприпаса.", weapon);
                        continue;
                    }

                    weapons.Add(new ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData
                    {
                        DefinitionId = definition.DefinitionId,
                        SlotId = slotId,
                        ParentPart = mount.AttachToTurret
                            ? ModernWarfareRTS.Simulation.Units.UnitWeaponParentPart.Turret
                            : ModernWarfareRTS.Simulation.Units.UnitWeaponParentPart.Body,
                        MountOffset = new float2(mount.MountOffset.x, mount.MountOffset.y),
                        RotationOffsetRadians = math.radians(mount.RotationOffset),
                        HasSeparateMount = (byte)(mount.HasSeparateSprite ? 1 : 0),
                        AimIndependently = (byte)(mount.HasSeparateSprite && mount.AimIndependently ? 1 : 0),
                        TurnSpeedRadiansPerSecond = math.radians(mount.TurnSpeed),
                        Damage = weapon.Damage,
                        TargetPriority = (int)weapon.TargetPriority,
                        RequireStationary = (byte)(weapon.RequireStationary ? 1 : 0),
                        MinRange = math.clamp(weapon.MinRange, 0f, math.max(0f, weapon.Range)),
                        Range = weapon.Range,
                        ReloadTime = weapon.ReloadTime,
                        ProjectileSpeed = math.max(0f, projectile.Speed),
                        ProjectileType = (int)projectile.Type,
                        MaxLifetime = projectile.MaxLifetime,
                        MaxTravelDistance = projectile.MaxTravelDistance,
                        SpreadAngleRadians = math.radians(projectile.SpreadAngleDegrees),
                        ExplosionRadius = projectile.ExplosionRadius,
                        FuseDelay = projectile.FuseDelay,
                        ImpactBehavior = projectile.ImpactBehavior,
                        HitRadius = math.max(0.01f, projectile.HitRadius),
                        DetonateOnMiss = (byte)(projectile.DetonateOnMiss ? 1 : 0),
                        UseBurstFire = (byte)(weapon.UseBurstFire ? 1 : 0),
                        BurstSizeMin = math.clamp(weapon.BurstSizeMin, 2, 10),
                        BurstSizeMax = math.clamp(weapon.BurstSizeMax, math.clamp(weapon.BurstSizeMin, 2, 10), 10),
                        BurstShotInterval = math.max(0.01f, weapon.BurstShotInterval),
                        BurstPauseMin = math.max(0f, weapon.BurstPauseMin),
                        BurstPauseMax = math.max(math.max(0f, weapon.BurstPauseMin), weapon.BurstPauseMax),
                        ShortBurstPauseMaxFactor = math.clamp(weapon.ShortBurstPauseMaxFactor, 0f, 1f)
                    });

                    if (mount.FirePoints == null)
                        continue;

                    for (int pointIndex = 0; pointIndex < mount.FirePoints.Length; pointIndex++)
                    {
                        UnitWeaponFirePoint point = mount.FirePoints[pointIndex];
                        if (point == null)
                            continue;

                        string pointName = string.IsNullOrWhiteSpace(point.PointId)
                            ? $"point_{pointIndex}"
                            : point.PointId.Trim();

                        firePoints.Add(new ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData
                        {
                            DefinitionId = definition.DefinitionId,
                            SlotId = slotId,
                            PointId = GetStableId(pointName),
                            LocalPosition = new float2(point.LocalPosition.x, point.LocalPosition.y)
                        });
                    }
                }
            }
        }

        public static WeaponDefinition FindAssignedWeapon(UnitDefinition definition, string slotId)
        {
            if (definition == null || string.IsNullOrWhiteSpace(slotId))
                return null;

            UnitWeaponAssignment[] assignments = definition.WeaponAssignments;
            if (assignments == null)
                return null;

            for (int i = 0; i < assignments.Length; i++)
            {
                UnitWeaponAssignment assignment = assignments[i];
                if (assignment == null || string.IsNullOrWhiteSpace(assignment.SlotId))
                    continue;

                if (string.Equals(assignment.SlotId.Trim(), slotId.Trim(), System.StringComparison.OrdinalIgnoreCase))
                    return assignment.Weapon;
            }

            return null;
        }

        private static int GetStableId(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < value.Length; i++)
                {
                    char character = char.ToLowerInvariant(value[i]);
                    hash ^= (byte)(character & 0xFF);
                    hash *= 16777619;
                    hash ^= (byte)(character >> 8);
                    hash *= 16777619;
                }

                int result = (int)(hash & 0x7FFFFFFF);
                return result == 0 ? 1 : result;
            }
        }
    }
}