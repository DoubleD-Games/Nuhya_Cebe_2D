using Unity.Collections;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Применяет изменения игровых профилей к уже созданным юнитам.
    /// Обновляет только конфигурацию встроенного оружия, сохраняя runtime-состояние.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    [UpdateAfter(typeof(UnitSpawnSystem))]
    public partial struct UnitDefinitionSyncSystem : ISystem
    {
        private EntityQuery _catalogQuery;
        private EntityQuery _unitQuery;
        private uint _lastAppliedRevision;
        private bool _hasAppliedRevision;

        public void OnCreate(ref SystemState state)
        {
            _catalogQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitDefinitionCatalogTag>(),
                ComponentType.ReadOnly<UnitDefinitionCatalogRevision>());
            _unitQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitDefinitionId>(),
                ComponentType.ReadWrite<UnitMovementConfiguration>(),
                ComponentType.ReadWrite<UnitDetectionRange>(),
                ComponentType.ReadWrite<UnitHealth>());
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
            using NativeArray<Entity> entities = _unitQuery.ToEntityArray(Allocator.Temp);
            int updatedCount = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                int definitionId = entityManager.GetComponentData<UnitDefinitionId>(entity).Value;
                if (!UnitDefinitionCatalogUtility.TryGetById(definitions, definitionId, out UnitDefinitionData definition))
                    continue;

                entityManager.SetComponentData(entity, definition.Movement);
                entityManager.SetComponentData(entity, new UnitDetectionRange { Radius = definition.DetectionRange });
                UnitHealth health = entityManager.GetComponentData<UnitHealth>(entity);
                health.Max = definition.MaxHealth;
                if (health.Current > health.Max)
                    health.Current = health.Max;
                entityManager.SetComponentData(entity, health);

                if (!entityManager.HasBuffer<UnitWeaponState>(entity))
                    continue;

                DynamicBuffer<UnitWeaponState> weapons = entityManager.GetBuffer<UnitWeaponState>(entity);
                int fallbackIndex = -1;
                for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
                {
                    if (weapons[weaponIndex].SlotId == UnitWeaponStateFactory.DefinitionWeaponSlotId)
                    {
                        fallbackIndex = weaponIndex;
                        break;
                    }
                }

                if (fallbackIndex >= 0)
                {
                    UnitWeaponState weapon = weapons[fallbackIndex];
                    UnitWeaponStateFactory.ApplyDefinition(ref weapon, definition);
                    weapons[fallbackIndex] = weapon;

                    if (entityManager.HasBuffer<UnitWeaponAmmoState>(entity))
                    {
                        DynamicBuffer<UnitWeaponAmmoState> ammoStates =
                            entityManager.GetBuffer<UnitWeaponAmmoState>(entity);
                        if (weapon.AmmoStartIndex >= 0 && weapon.AmmoStartIndex < ammoStates.Length)
                        {
                            ammoStates[weapon.AmmoStartIndex] =
                                UnitWeaponStateFactory.CreateAmmoFromDefinition(definition);
                        }
                    }
                }
                else if (weapons.Length == 0)
                {
                    UnitWeaponState fallbackWeapon =
                        UnitWeaponStateFactory.CreateFromDefinition(definition, 0f);

                    if (entityManager.HasBuffer<UnitWeaponAmmoState>(entity))
                    {
                        DynamicBuffer<UnitWeaponAmmoState> ammoStates =
                            entityManager.GetBuffer<UnitWeaponAmmoState>(entity);
                        fallbackWeapon.AmmoStartIndex = ammoStates.Length;
                        fallbackWeapon.AmmoCount = 1;
                        ammoStates.Add(UnitWeaponStateFactory.CreateAmmoFromDefinition(definition));
                    }

                    weapons.Add(fallbackWeapon);
                }
                updatedCount++;
            }

            _lastAppliedRevision = revision.Value;
            _hasAppliedRevision = true;
            if (updatedCount > 0)
                UnityEngine.Debug.Log($"Изменения игровых профилей применены к существующим юнитам: {updatedCount}.");
        }
    }
}