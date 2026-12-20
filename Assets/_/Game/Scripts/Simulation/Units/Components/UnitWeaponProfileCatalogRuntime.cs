using Unity.Entities;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Создаёт ECS-каталог профилей в обычной сцене, не требующей SubScene.
    /// </summary>
    public static class UnitWeaponProfileCatalogRuntime
    {
        public static void Ensure(
            EntityManager entityManager,
            UnitVehicleVisualProfile[] profiles)
        {
            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>()
            );

            if (!query.IsEmptyIgnoreFilter)
                return;

            Entity catalogEntity = entityManager.CreateEntity(
                typeof(UnitWeaponProfileCatalogTag)
            );

            DynamicBuffer<UnitWeaponProfileData> weaponBuffer =
                entityManager.AddBuffer<UnitWeaponProfileData>(catalogEntity);
            DynamicBuffer<UnitWeaponProfileFirePointData> firePointBuffer =
                entityManager.AddBuffer<UnitWeaponProfileFirePointData>(catalogEntity);

            UnitWeaponProfileCatalogBuilder.Populate(
                profiles,
                weaponBuffer,
                firePointBuffer
            );
        }
    }
}
