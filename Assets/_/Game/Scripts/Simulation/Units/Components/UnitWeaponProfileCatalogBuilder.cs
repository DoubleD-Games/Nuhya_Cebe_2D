using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Преобразует ScriptableObject-профили в неизменяемые ECS-данные.
    /// Сначала формирует обычные управляемые списки, затем вызывающий код
    /// записывает каждый ECS-буфер отдельно, не удерживая устаревающие ссылки.
    /// </summary>
    public static class UnitWeaponProfileCatalogBuilder
    {
        public static void Build(
            UnitVehicleVisualProfile[] profiles,
            out List<UnitWeaponProfileData> weapons,
            out List<UnitWeaponProfileFirePointData> firePoints)
        {
            weapons = new List<UnitWeaponProfileData>();
            firePoints = new List<UnitWeaponProfileFirePointData>();

            if (profiles == null)
                return;

            for (int profileId = 0; profileId < profiles.Length; profileId++)
            {
                UnitVehicleVisualProfile profile = profiles[profileId];
                if (profile == null || profile.WeaponVisuals == null)
                    continue;

                HashSet<int> usedSlotIds = new HashSet<int>();

                for (int weaponIndex = 0; weaponIndex < profile.WeaponVisuals.Length; weaponIndex++)
                {
                    UnitWeaponVisualDefinition weapon = profile.WeaponVisuals[weaponIndex];
                    if (weapon == null)
                        continue;

                    string slotName = weapon.SlotId == null ? string.Empty : weapon.SlotId.Trim();
                    if (slotName.Length == 0)
                    {
                        UnityEngine.Debug.LogError(
                            $"В профиле «{profile.name}» у установки №{weaponIndex} не задан SlotId.",
                            profile
                        );
                        continue;
                    }

                    int slotId = GetStableId(slotName);
                    if (!usedSlotIds.Add(slotId))
                    {
                        UnityEngine.Debug.LogError(
                            $"В профиле «{profile.name}» обнаружен повторяющийся или конфликтующий SlotId: {slotName}.",
                            profile
                        );
                        continue;
                    }

                    weapons.Add(new UnitWeaponProfileData
                    {
                        ProfileId = profileId,
                        SlotId = slotId,
                        ParentPart = weapon.AttachToTurret
                            ? UnitWeaponParentPart.Turret
                            : UnitWeaponParentPart.Body,
                        MountOffset = new float2(weapon.MountOffset.x, weapon.MountOffset.y),
                        RotationOffsetRadians = math.radians(weapon.RotationOffset),
                        HasSeparateMount = (byte)(weapon.HasSeparateSprite ? 1 : 0),
                        AimIndependently = (byte)(weapon.HasSeparateSprite && weapon.AimIndependently ? 1 : 0),
                        TurnSpeedRadiansPerSecond = math.radians(weapon.TurnSpeed),
                        Damage = weapon.Damage,
                        Range = weapon.Range,
                        ReloadTime = weapon.ReloadTime,
                        ProjectileSpeed = weapon.ProjectileSpeed,
                        ProjectileType = (int)weapon.ProjectileType,
                        MaxLifetime = weapon.MaxLifetime,
                        MaxTravelDistance = weapon.MaxTravelDistance,
                        SpreadAngleRadians = math.radians(weapon.SpreadAngleDegrees),
                        ExplosionRadius = weapon.ExplosionRadius,
                        FuseDelay = weapon.FuseDelay,
                        GravityScale = weapon.GravityScale,
                        UseBurstFire = (byte)(weapon.UseBurstFire ? 1 : 0),
                        BurstSizeMin = math.clamp(weapon.BurstSizeMin, 2, 10),
                        BurstSizeMax = math.clamp(weapon.BurstSizeMax, math.clamp(weapon.BurstSizeMin, 2, 10), 10),
                        BurstShotInterval = math.max(0.01f, weapon.BurstShotInterval),
                        BurstPauseMin = math.max(0f, weapon.BurstPauseMin),
                        BurstPauseMax = math.max(math.max(0f, weapon.BurstPauseMin), weapon.BurstPauseMax),
                        ShortBurstPauseMaxFactor = math.clamp(weapon.ShortBurstPauseMaxFactor, 0f, 1f)
                    });

                    if (weapon.FirePoints == null)
                        continue;

                    for (int pointIndex = 0; pointIndex < weapon.FirePoints.Length; pointIndex++)
                    {
                        UnitWeaponFirePoint firePoint = weapon.FirePoints[pointIndex];
                        if (firePoint == null)
                            continue;

                        string pointName = string.IsNullOrWhiteSpace(firePoint.PointId)
                            ? $"point_{pointIndex}"
                            : firePoint.PointId.Trim();

                        firePoints.Add(new UnitWeaponProfileFirePointData
                        {
                            ProfileId = profileId,
                            SlotId = slotId,
                            PointId = GetStableId(pointName),
                            LocalPosition = new float2(
                                firePoint.LocalPosition.x,
                                firePoint.LocalPosition.y
                            )
                        });
                    }
                }
            }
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
