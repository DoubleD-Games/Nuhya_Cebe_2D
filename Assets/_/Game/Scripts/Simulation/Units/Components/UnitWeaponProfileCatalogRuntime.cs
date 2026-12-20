using Unity.Entities;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Создаёт и обновляет ECS-каталог вооружения на основе игровых профилей юнитов.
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

            Entity catalogEntity = query.IsEmptyIgnoreFilter
                ? Entity.Null
                : query.GetSingletonEntity();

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
                out var firePoints);

            if (catalogEntity == Entity.Null)
                catalogEntity = entityManager.CreateEntity(typeof(UnitWeaponProfileCatalogTag));

            DynamicBuffer<UnitWeaponProfileData> weaponBuffer;
            if (entityManager.HasBuffer<UnitWeaponProfileData>(catalogEntity))
            {
                weaponBuffer = entityManager.GetBuffer<UnitWeaponProfileData>(catalogEntity);
                weaponBuffer.Clear();
            }
            else
            {
                weaponBuffer = entityManager.AddBuffer<UnitWeaponProfileData>(catalogEntity);
            }

            for (int i = 0; i < weapons.Count; i++)
                weaponBuffer.Add(weapons[i]);

            DynamicBuffer<UnitWeaponProfileFirePointData> firePointBuffer;
            if (entityManager.HasBuffer<UnitWeaponProfileFirePointData>(catalogEntity))
            {
                firePointBuffer = entityManager.GetBuffer<UnitWeaponProfileFirePointData>(catalogEntity);
                firePointBuffer.Clear();
            }
            else
            {
                firePointBuffer = entityManager.AddBuffer<UnitWeaponProfileFirePointData>(catalogEntity);
            }

            for (int i = 0; i < firePoints.Count; i++)
                firePointBuffer.Add(firePoints[i]);
        }
    }
}