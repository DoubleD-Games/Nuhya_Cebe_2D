using Unity.Entities;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Запекает настройки оружия и доступного боекомплекта в ECS-каталог.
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

            AddComponent<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileCatalogTag>(catalogEntity);

            UnitWeaponProfileCatalogBuilder.Build(
                authoring.UnitDefinitions,
                out var weapons,
                out var ammoProfiles,
                out var firePoints
            );

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData> weaponBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData>(catalogEntity);
            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileAmmoData> ammoBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileAmmoData>(catalogEntity);
            for (int i = 0; i < ammoProfiles.Count; i++)
                ammoBuffer.Add(ammoProfiles[i]);

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData> firePointBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData>(catalogEntity);
            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }
    }
}
