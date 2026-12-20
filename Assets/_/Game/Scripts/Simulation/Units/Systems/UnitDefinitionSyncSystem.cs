using Unity.Collections;
using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Применяет изменения игровых профилей к уже созданным юнитам.
    /// Обновление выполняется только при изменении версии каталога.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    [UpdateAfter(typeof(UnitSpawnSystem))]
    public partial struct UnitDefinitionSyncSystem : ISystem
    {
        private EntityQuery _catalogQuery;
        private EntityQuery _unitQuery;
        private EntityQuery _projectileCatalogQuery;

        private uint _lastAppliedRevision;
        private bool _hasAppliedRevision;

        public void OnCreate(ref SystemState state)
        {
            _catalogQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitDefinitionCatalogTag>(),
                ComponentType.ReadOnly<UnitDefinitionCatalogRevision>()
            );

            _unitQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitDefinitionId>(),
                ComponentType.ReadWrite<UnitMovementConfiguration>(),
                ComponentType.ReadWrite<UnitDetectionRange>(),
                ComponentType.ReadWrite<UnitHealth>(),
                ComponentType.ReadWrite<UnitWeaponStats>()
            );

            _projectileCatalogQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<DefaultProjectileDefinitionTag>()
            );
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_catalogQuery.IsEmptyIgnoreFilter)
                return;

            EntityManager entityManager = state.EntityManager;
            Entity catalogEntity = _catalogQuery.GetSingletonEntity();

            UnitDefinitionCatalogRevision revision =
                entityManager.GetComponentData<UnitDefinitionCatalogRevision>(catalogEntity);

            if (_hasAppliedRevision && revision.Value == _lastAppliedRevision)
                return;

            DynamicBuffer<UnitDefinitionData> definitions =
                entityManager.GetBuffer<UnitDefinitionData>(catalogEntity, true);

            bool hasProjectileCatalog = !_projectileCatalogQuery.IsEmptyIgnoreFilter;
            DynamicBuffer<ProjectileDefinitionData> projectileDefinitions = default;

            if (hasProjectileCatalog)
            {
                Entity projectileCatalogEntity =
                    _projectileCatalogQuery.GetSingletonEntity();

                projectileDefinitions =
                    entityManager.GetBuffer<ProjectileDefinitionData>(
                        projectileCatalogEntity,
                        true
                    );
            }

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            int updatedCount = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                int definitionId =
                    entityManager.GetComponentData<UnitDefinitionId>(entity).Value;

                if (!UnitDefinitionCatalogUtility.TryGetById(
                    definitions,
                    definitionId,
                    out UnitDefinitionData definition))
                    continue;

                entityManager.SetComponentData(
                    entity,
                    definition.Movement
                );

                entityManager.SetComponentData(
                    entity,
                    new UnitDetectionRange
                    {
                        Radius = definition.DetectionRange
                    }
                );

                UnitHealth health =
                    entityManager.GetComponentData<UnitHealth>(entity);

                health.Max = definition.MaxHealth;
                if (health.Current > health.Max)
                    health.Current = health.Max;

                entityManager.SetComponentData(entity, health);

                UnitWeaponStats weaponStats =
                    entityManager.GetComponentData<UnitWeaponStats>(entity);

                weaponStats.Range = definition.WeaponRange;
                weaponStats.ReloadTime = definition.ReloadTime;

                if (hasProjectileCatalog &&
                    TryGetProjectileDefinition(
                        projectileDefinitions,
                        weaponStats.ProjectileType,
                        out ProjectileDefinitionData projectileDefinition))
                {
                    weaponStats.Damage =
                        projectileDefinition.Damage * definition.DamageMultiplier;
                }

                entityManager.SetComponentData(entity, weaponStats);
                updatedCount++;
            }

            _lastAppliedRevision = revision.Value;
            _hasAppliedRevision = true;

            if (updatedCount > 0)
            {
                UnityEngine.Debug.Log(
                    $"Изменения игровых профилей применены к существующим юнитам: {updatedCount}."
                );
            }
        }

        private static bool TryGetProjectileDefinition(
            DynamicBuffer<ProjectileDefinitionData> definitions,
            int type,
            out ProjectileDefinitionData result)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                ProjectileDefinitionData definition = definitions[i];
                if (definition.Type != type)
                    continue;

                result = definition;
                return true;
            }

            result = default;
            return false;
        }
    }
}