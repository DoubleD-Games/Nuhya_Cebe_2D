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

            UnitWeaponProfileCatalogBuilder.Build(
                profiles,
                out var weapons,
                out var firePoints
            );

            // Каждый буфер создаётся и заполняется отдельно.
            // AddBuffer может вызвать structural change, поэтому нельзя
            // заранее получать и удерживать ссылки сразу на оба буфера.
            DynamicBuffer<UnitWeaponProfileData> weaponBuffer =
                entityManager.AddBuffer<UnitWeaponProfileData>(catalogEntity);

            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<UnitWeaponProfileFirePointData> firePointBuffer =
                entityManager.AddBuffer<UnitWeaponProfileFirePointData>(catalogEntity);

            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }

        /// <summary>
        /// Перестраивает ECS-каталог после изменения ScriptableObject в Inspector.
        /// </summary>
        public static void Refresh(
            EntityManager entityManager,
            UnitVehicleVisualProfile[] profiles)
        {
            UnitWeaponProfileCatalogBuilder.Build(
                profiles,
                out var weapons,
                out var firePoints
            );

            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>()
            );

            Entity catalogEntity;
            if (query.IsEmptyIgnoreFilter)
            {
                catalogEntity = entityManager.CreateEntity(typeof(UnitWeaponProfileCatalogTag));
                DynamicBuffer<UnitWeaponProfileData> newWeaponBuffer =
                    entityManager.AddBuffer<UnitWeaponProfileData>(catalogEntity);
                for (int i = 0; i < weapons.Count; i++)
                    newWeaponBuffer.Add(weapons[i]);

                DynamicBuffer<UnitWeaponProfileFirePointData> newFirePointBuffer =
                    entityManager.AddBuffer<UnitWeaponProfileFirePointData>(catalogEntity);
                for (int i = 0; i < firePoints.Count; i++)
                    newFirePointBuffer.Add(firePoints[i]);

                return;
            }

            catalogEntity = query.GetSingletonEntity();

            DynamicBuffer<UnitWeaponProfileData> weaponBuffer =
                entityManager.GetBuffer<UnitWeaponProfileData>(catalogEntity);
            weaponBuffer.Clear();
            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<UnitWeaponProfileFirePointData> firePointBuffer =
                entityManager.GetBuffer<UnitWeaponProfileFirePointData>(catalogEntity);
            firePointBuffer.Clear();
            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }
    }
}
