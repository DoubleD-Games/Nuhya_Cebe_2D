using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Собирает конфигурации оружия, боекомплекта и геометрию установок из профилей техники.
    /// </summary>
    public static class UnitWeaponProfileCatalogBuilder
    {
        public static void Build(
            UnitDefinition[] definitions,
            out List<UnitWeaponProfileData> weapons,
            out List<UnitWeaponProfileAmmoData> ammoProfiles,
            out List<UnitWeaponProfileFirePointData> firePoints)
        {
            weapons = new List<UnitWeaponProfileData>();
            ammoProfiles = new List<UnitWeaponProfileAmmoData>();
            firePoints = new List<UnitWeaponProfileFirePointData>();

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

                    string slotName = string.IsNullOrWhiteSpace(mount.SlotId) ? string.Empty : mount.SlotId.Trim();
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

                    int ammoStartIndex = ammoProfiles.Count;
                    int ammoCount = AddAmmoProfiles(definition, weapon, slotId, ammoProfiles);
                    if (ammoCount == 0)
                    {
                        UnityEngine.Debug.LogError($"Для оружия «{weapon.name}» не настроен ни один корректный вариант боеприпаса.", weapon);
                        continue;
                    }

                    UnitWeaponProfileAmmoData firstAmmo = ammoProfiles[ammoStartIndex];

                    weapons.Add(new UnitWeaponProfileData
                    {
                        DefinitionId = definition.DefinitionId,
                        SlotId = slotId,
                        ParentPart = mount.AttachToTurret ? UnitWeaponParentPart.Turret : UnitWeaponParentPart.Body,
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
                        AmmoStartIndex = ammoStartIndex,
                        AmmoCount = ammoCount,
                        AmmoCapacity = math.max(1, weapon.AmmoCapacity),
                        ProjectileSpeed = firstAmmo.ProjectileSpeed,
                        ProjectileType = firstAmmo.ProjectileType,
                        MaxLifetime = firstAmmo.MaxLifetime,
                        MaxTravelDistance = firstAmmo.MaxTravelDistance,
                        SpreadAngleRadians = firstAmmo.SpreadAngleRadians,
                        ExplosionRadius = firstAmmo.ExplosionRadius,
                        FuseDelay = firstAmmo.FuseDelay,
                        ImpactBehavior = firstAmmo.ImpactBehavior,
                        HitRadius = firstAmmo.HitRadius,
                        DetonateOnMiss = firstAmmo.DetonateOnMiss,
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

                        string pointName = string.IsNullOrWhiteSpace(point.PointId) ? $"point_{pointIndex}" : point.PointId.Trim();
                        firePoints.Add(new UnitWeaponProfileFirePointData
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

        private static int AddAmmoProfiles(
            UnitDefinition definition,
            WeaponDefinition weapon,
            int slotId,
            List<UnitWeaponProfileAmmoData> output)
        {
            int startCount = output.Count;
            WeaponAmmoLoadoutEntry[] loadout = weapon.AmmoLoadout;

            if (loadout != null && loadout.Length > 0)
            {
                int remainingCapacity = math.max(1, weapon.AmmoCapacity);
                for (int i = 0; i < loadout.Length; i++)
                {
                    WeaponAmmoLoadoutEntry entry = loadout[i];
                    WeaponAmmoDefinition ammo = entry != null ? entry.Ammo : null;
                    if (ammo == null || ammo.Projectile == null)
                    {
                        UnityEngine.Debug.LogError($"В оружии «{weapon.name}» вариант боеприпаса №{i} не имеет Projectile Definition.", weapon);
                        continue;
                    }

                    int requestedRounds = math.max(0, entry.StartingRounds);
                    int loadedRounds = math.min(requestedRounds, remainingCapacity);
                    if (loadedRounds != requestedRounds)
                    {
                        UnityEngine.Debug.LogError(
                            $"Боекомплект оружия «{weapon.name}» превышает вместимость {weapon.AmmoCapacity}. Лишние снаряды не загружены.",
                            weapon
                        );
                    }

                    remainingCapacity -= loadedRounds;
                    output.Add(CreateAmmoData(
                        definition.DefinitionId,
                        slotId,
                        ammo.Projectile,
                        ammo.AmmoId,
                        loadedRounds,
                        ammo.TargetMask,
                        ammo.Damage >= 0f ? ammo.Damage : weapon.Damage
                    ));
                }
            }
            else if (weapon.ProjectileDefinition != null)
            {
                output.Add(CreateAmmoData(
                    definition.DefinitionId,
                    slotId,
                    weapon.ProjectileDefinition,
                    "default",
                    math.max(1, weapon.AmmoCapacity),
                    WeaponAmmoTargetMask.All,
                    weapon.Damage
                ));
            }

            return output.Count - startCount;
        }

        private static UnitWeaponProfileAmmoData CreateAmmoData(
            int definitionId,
            int slotId,
            ProjectileDefinition projectile,
            string ammoId,
            int startingRounds,
            WeaponAmmoTargetMask targetMask,
            float damage)
        {
            return new UnitWeaponProfileAmmoData
            {
                DefinitionId = definitionId,
                SlotId = slotId,
                AmmoId = new Unity.Collections.FixedString64Bytes(string.IsNullOrWhiteSpace(ammoId) ? "default" : ammoId.Trim()),
                StartingRounds = math.max(0, startingRounds),
                TargetMask = targetMask,
                Damage = math.max(0f, damage),
                ProjectileSpeed = math.max(0f, projectile.Speed),
                ProjectileType = (int)projectile.Type,
                MaxLifetime = projectile.MaxLifetime,
                MaxTravelDistance = projectile.MaxTravelDistance,
                SpreadAngleRadians = math.radians(projectile.SpreadAngleDegrees),
                ExplosionRadius = projectile.ExplosionRadius,
                FuseDelay = projectile.FuseDelay,
                ImpactBehavior = projectile.ImpactBehavior,
                HitRadius = math.max(0.01f, projectile.HitRadius),
                DetonateOnMiss = (byte)(projectile.DetonateOnMiss ? 1 : 0)
            };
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
