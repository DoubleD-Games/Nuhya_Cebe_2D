using Unity.Entities;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Создаёт и обновляет ECS-каталог вооружения и боекомплекта.
    /// </summary>
    public static class UnitWeaponProfileCatalogRuntime
    {
        public static void Ensure(EntityManager entityManager, UnitDefinition[] definitions)
        {
            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>());
            if (!query.IsEmptyIgnoreFilter)
                return;

            WriteCatalog(entityManager, Entity.Null, definitions);
        }

        public static void Refresh(EntityManager entityManager, UnitDefinition[] definitions)
        {
            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>());
            Entity catalogEntity = query.IsEmptyIgnoreFilter ? Entity.Null : query.GetSingletonEntity();
            WriteCatalog(entityManager, catalogEntity, definitions);
        }

        private static void WriteCatalog(
            EntityManager entityManager,
            Entity catalogEntity,
            UnitDefinition[] definitions)
        {
            UnitWeaponProfileCatalogBuilder.Build(
                definitions,
                out var weapons,
                out var ammoProfiles,
                out var firePoints);

            if (catalogEntity == Entity.Null)
                catalogEntity = entityManager.CreateEntity(typeof(UnitWeaponProfileCatalogTag));

            DynamicBuffer<UnitWeaponProfileData> weaponBuffer =
                entityManager.HasBuffer<UnitWeaponProfileData>(catalogEntity)
                    ? entityManager.GetBuffer<UnitWeaponProfileData>(catalogEntity)
                    : entityManager.AddBuffer<UnitWeaponProfileData>(catalogEntity);
            weaponBuffer.Clear();
            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<UnitWeaponProfileAmmoData> ammoBuffer =
                entityManager.HasBuffer<UnitWeaponProfileAmmoData>(catalogEntity)
                    ? entityManager.GetBuffer<UnitWeaponProfileAmmoData>(catalogEntity)
                    : entityManager.AddBuffer<UnitWeaponProfileAmmoData>(catalogEntity);
            ammoBuffer.Clear();
            for (int i = 0; i < ammoProfiles.Count; i++)
                ammoBuffer.Add(ammoProfiles[i]);

            DynamicBuffer<UnitWeaponProfileFirePointData> firePointBuffer =
                entityManager.HasBuffer<UnitWeaponProfileFirePointData>(catalogEntity)
                    ? entityManager.GetBuffer<UnitWeaponProfileFirePointData>(catalogEntity)
                    : entityManager.AddBuffer<UnitWeaponProfileFirePointData>(catalogEntity);
            firePointBuffer.Clear();
            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }
    }
}
