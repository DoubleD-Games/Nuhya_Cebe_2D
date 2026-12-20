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

            UnitWeaponProfileCatalogBuilder.Build(
                authoring.UnitDefinitions,
                out var weapons,
                out var firePoints
            );

            // Не создаём оба DynamicBuffer заранее: создание/изменение
            // второго буфера может инвалидировать ссылку на первый.
            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData> weaponBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileData>(catalogEntity);

            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData> firePointBuffer =
                AddBuffer<ModernWarfareRTS.Simulation.Units.UnitWeaponProfileFirePointData>(catalogEntity);

            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }
    }
}
