using Unity.Entities;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Запекает настройки вооружения профилей в ECS-каталог для SubScene.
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

            AddComponent<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileCatalogTag>(
                catalogEntity
            );

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData> weaponBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData>(catalogEntity);
            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData> firePointBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData>(catalogEntity);

            UnitWeaponProfileCatalogBuilder.Populate(
                authoring.ProfilesById,
                weaponBuffer,
                firePointBuffer
            );
        }
    }
}
