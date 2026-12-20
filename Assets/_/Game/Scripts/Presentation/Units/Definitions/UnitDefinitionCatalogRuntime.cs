using Unity.Entities;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Создаёт и обновляет ECS-каталог игровых профилей в обычной Unity-сцене.
    /// </summary>
    public static class UnitDefinitionCatalogRuntime
    {
        public static void Ensure(EntityManager entityManager, UnitDefinition[] definitions)
        {
            if (definitions == null || definitions.Length == 0)
                return;

            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitDefinitionCatalogTag>()
            );

            if (!query.IsEmptyIgnoreFilter)
            {
                EnsureRevisionComponent(entityManager, query.GetSingletonEntity());
                return;
            }

            WriteCatalog(entityManager, Entity.Null, definitions);
        }

        public static void Refresh(EntityManager entityManager, UnitDefinition[] definitions)
        {
            if (definitions == null || definitions.Length == 0)
                return;

            using EntityQuery query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitDefinitionCatalogTag>()
            );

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
            UnitDefinitionCatalogBuilder.Build(definitions, out var entries);

            if (catalogEntity == Entity.Null)
                catalogEntity = entityManager.CreateEntity(typeof(UnitDefinitionCatalogTag));

            EnsureRevisionComponent(entityManager, catalogEntity);

            DynamicBuffer<UnitDefinitionData> buffer;
            if (entityManager.HasBuffer<UnitDefinitionData>(catalogEntity))
            {
                buffer = entityManager.GetBuffer<UnitDefinitionData>(catalogEntity);
                buffer.Clear();
            }
            else
            {
                buffer = entityManager.AddBuffer<UnitDefinitionData>(catalogEntity);
            }

            for (int i = 0; i < entries.Count; i++)
                buffer.Add(entries[i]);

            UnitDefinitionCatalogRevision revision =
                entityManager.GetComponentData<UnitDefinitionCatalogRevision>(catalogEntity);

            unchecked
            {
                revision.Value++;
            }

            if (revision.Value == 0)
                revision.Value = 1;

            entityManager.SetComponentData(catalogEntity, revision);
        }

        private static void EnsureRevisionComponent(
            EntityManager entityManager,
            Entity catalogEntity)
        {
            if (entityManager.HasComponent<UnitDefinitionCatalogRevision>(catalogEntity))
                return;

            entityManager.AddComponentData(
                catalogEntity,
                new UnitDefinitionCatalogRevision { Value = 1 }
            );
        }
    }
}