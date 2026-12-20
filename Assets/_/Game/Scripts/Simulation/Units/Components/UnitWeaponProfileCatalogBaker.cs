using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Запекает настройки вооружения профилей в ECS-каталог.
    /// </summary>
    public sealed class UnitWeaponProfileCatalogBaker : Baker<UnitVehicleSpritePresentation>
    {
        public override void Bake(UnitVehicleSpritePresentation authoring)
        {
            Entity catalogEntity = CreateAdditionalEntity(
                TransformUsageFlags.None,
                false,
                "Каталог вооружения профилей"
            );

            AddComponent<UnitWeaponProfileCatalogTag>(catalogEntity);

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData> weaponBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData>(catalogEntity);
            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData> firePointBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData>(catalogEntity);

            UnitVehicleVisualProfile[] profiles = authoring.ProfilesById;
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
                        Debug.LogError(
                            $"В профиле «{profile.name}» у установки №{weaponIndex} не задан SlotId.",
                            profile
                        );
                        continue;
                    }

                    int slotId = GetStableSlotId(slotName);
                    if (!usedSlotIds.Add(slotId))
                    {
                        Debug.LogError(
                            $"В профиле «{profile.name}» обнаружен повторяющийся или конфликтующий SlotId: {slotName}.",
                            profile
                        );
                        continue;
                    }

                    UnitWeaponParentPart parentPart = weapon.AttachToTurret
                        ? UnitWeaponParentPart.Turret
                        : UnitWeaponParentPart.Body;

                    weaponBuffer.Add(new ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData
                    {
                        ProfileId = profileId,
                        SlotId = slotId,
                        ParentPart = parentPart,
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
                        GravityScale = weapon.GravityScale
                    });

                    if (weapon.FirePoints == null)
                        continue;

                    for (int pointIndex = 0; pointIndex < weapon.FirePoints.Length; pointIndex++)
                    {
                        UnitWeaponFirePoint firePoint = weapon.FirePoints[pointIndex];
                        if (firePoint == null)
                            continue;

                        firePointBuffer.Add(new ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData
                        {
                            ProfileId = profileId,
                            SlotId = slotId,
                            PointId = GetStableSlotId(string.IsNullOrWhiteSpace(firePoint.PointId) ? $"point_{pointIndex}" : firePoint.PointId.Trim()),
                            LocalPosition = new float2(
                                firePoint.LocalPosition.x,
                                firePoint.LocalPosition.y
                            )
                        });
                    }
                }
            }
        }

        private static int GetStableSlotId(string value)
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
