using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

using ModernWarfareRTS.Simulation.Testing;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct UnitSpawnSystem : ISystem
    {
        private const int UNIT_COUNT = 50;
        private const int STARTING_UNIT_DEFINITION_ID = 1005;
        private const int BLUE_TEAM = 0;
        private const int RED_TEAM = 1;

        private bool _hasSpawned;
        private EntityQuery _testLabModeQuery;
        private EntityQuery _weaponProfileCatalogQuery;
        private EntityQuery _unitDefinitionCatalogQuery;

        public void OnCreate(ref SystemState state)
        {
            _testLabModeQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTestLabModeTag>()
            );
            _weaponProfileCatalogQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>()
            );
            _unitDefinitionCatalogQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitDefinitionCatalogTag>()
            );
        }

        public void OnUpdate(ref SystemState state)
        {
            if (!_testLabModeQuery.IsEmptyIgnoreFilter)
            {
                _hasSpawned = false;
                return;
            }

            if (_hasSpawned)
                return;

            if (_weaponProfileCatalogQuery.IsEmptyIgnoreFilter ||
                _unitDefinitionCatalogQuery.IsEmptyIgnoreFilter)
                return;

            EntityManager entityManager = state.EntityManager;

            Entity unitDefinitionCatalogEntity =
                _unitDefinitionCatalogQuery.GetSingletonEntity();

            DynamicBuffer<UnitDefinitionData> unitDefinitions =
                entityManager.GetBuffer<UnitDefinitionData>(
                    unitDefinitionCatalogEntity,
                    true
                );

            if (!UnitDefinitionCatalogUtility.TryGetById(
                unitDefinitions,
                STARTING_UNIT_DEFINITION_ID,
                out UnitDefinitionData unitDefinition))
            {
                UnityEngine.Debug.LogError(
                    $"В UnitDefinitionCatalog не найден DefinitionId {STARTING_UNIT_DEFINITION_ID} для стартовой БМП-1."
                );
                return;
            }

            bool hasWeaponProfileCatalog = !_weaponProfileCatalogQuery.IsEmptyIgnoreFilter;
            DynamicBuffer<UnitWeaponProfileData> weaponProfiles = default;
            DynamicBuffer<UnitWeaponProfileAmmoData> ammoProfiles = default;
            DynamicBuffer<UnitWeaponProfileFirePointData> profileFirePoints = default;

            if (hasWeaponProfileCatalog)
            {
                Entity weaponCatalogEntity = _weaponProfileCatalogQuery.GetSingletonEntity();
                weaponProfiles = entityManager.GetBuffer<UnitWeaponProfileData>(
                    weaponCatalogEntity,
                    true
                );
                ammoProfiles = entityManager.GetBuffer<UnitWeaponProfileAmmoData>(weaponCatalogEntity, true);
                profileFirePoints = entityManager.GetBuffer<UnitWeaponProfileFirePointData>(
                    weaponCatalogEntity,
                    true
                );
            }

            EntityArchetype archetype =
                entityManager.CreateArchetype(
                    typeof(UnitTag),
                    typeof(UnitPosition),
                    typeof(UnitMovement),
                    typeof(UnitMovementIntent),
                    typeof(UnitMovementConfiguration),
                    typeof(UnitMovementState),
                    typeof(UnitDetectionRange),
                    typeof(UnitTeam),
                    typeof(UnitRoleComponent),
                    typeof(UnitDefinitionId),
                    typeof(UnitVisualProfileId),
                    typeof(UnitDetectedTarget),
                    typeof(UnitCurrentTarget),
                    typeof(UnitAttackTargetOrder),
                    typeof(UnitHealth),
                    typeof(UnitTurretState),
                    typeof(UnitWeaponState),
                    typeof(UnitWeaponAmmoState),
                    typeof(UnitWeaponFirePointState)
                );

            using NativeArray<Entity> entities =
                entityManager.CreateEntity(archetype, UNIT_COUNT, Allocator.Temp);

            int gridWidth = (int)math.ceil(math.sqrt(UNIT_COUNT));
            int blueCount = 0;
            int redCount = 0;

            for (int i = 0; i < UNIT_COUNT; i++)
            {
                int x = i % gridWidth;
                int y = i / gridWidth;

                float2 position = new float2(
                    (x - (gridWidth - 1) * 0.5f) * 1.25f,
                    (y - (gridWidth - 1) * 0.5f) * 1.25f
                );

                int team = x < gridWidth / 2 ? BLUE_TEAM : RED_TEAM;

                if (team == BLUE_TEAM) blueCount++;
                else redCount++;

                entityManager.SetComponentData(entities[i],
                    new UnitPosition { Value = position });
                entityManager.SetComponentData(entities[i],
                    new UnitMovement
                    {
                        Direction = float2.zero,
                        Speed = 0f
                    });

                entityManager.SetComponentData(
                    entities[i],
                    unitDefinition.Movement
                );

                float2 initialHeading =
                    UnitMovementConfigurationFactory.GetInitialHeading();

                entityManager.SetComponentData(entities[i],
                    new UnitMovementState
                    {
                        Heading = initialHeading,
                        CurrentSpeed = 0f,
                        AngularVelocity = 0f
                    });

                float initialTurretAngle = math.atan2(
                    initialHeading.y,
                    initialHeading.x
                );

                entityManager.SetComponentData(entities[i],
                    new UnitTurretState
                    {
                        CurrentAngleRadians = initialTurretAngle,
                        DesiredAngleRadians = initialTurretAngle,
                        TurnSpeedRadiansPerSecond = math.PI,
                        HasTarget = 0
                    });
                entityManager.SetComponentData(entities[i],
                    new UnitDetectionRange { Radius = unitDefinition.DetectionRange });
                entityManager.SetComponentData(entities[i],
                    new UnitTeam { Value = team });
                entityManager.SetComponentData(entities[i],
                    new UnitRoleComponent { Value = unitDefinition.Role });
                entityManager.SetComponentData(entities[i],
                    new UnitDefinitionId { Value = unitDefinition.DefinitionId });
                int visualProfileId = unitDefinition.VisualProfileId >= 0
                    ? unitDefinition.VisualProfileId
                    : (int)UnitRole.InfantryFightingVehicle;
                entityManager.SetComponentData(entities[i],
                    new UnitVisualProfileId { Value = visualProfileId });

                if (hasWeaponProfileCatalog)
                {
                    CopyWeaponProfileToUnit(
                        entityManager,
                        entities[i],
                        unitDefinition.DefinitionId,
                        initialTurretAngle,
                        weaponProfiles,
                        ammoProfiles,
                        profileFirePoints
                    );
                }
                DynamicBuffer<UnitWeaponState> weaponStates =
                    entityManager.GetBuffer<UnitWeaponState>(entities[i]);
                if (weaponStates.Length == 0)
                {
                    DynamicBuffer<UnitWeaponAmmoState> ammoStates = entityManager.GetBuffer<UnitWeaponAmmoState>(entities[i]);
                    UnitWeaponState fallbackWeapon = UnitWeaponStateFactory.CreateFromDefinition(unitDefinition, initialTurretAngle);
                    fallbackWeapon.AmmoStartIndex = ammoStates.Length;
                    fallbackWeapon.AmmoCount = 1;
                    ammoStates.Add(UnitWeaponStateFactory.CreateAmmoFromDefinition(unitDefinition));
                    weaponStates.Add(fallbackWeapon);
                }
                entityManager.SetComponentData(entities[i],
                    new UnitCurrentTarget { Value = Entity.Null });
                entityManager.SetComponentData(entities[i],
                    new UnitAttackTargetOrder
                    {
                        Target = Entity.Null,
                        HasTarget = 0
                    });
                entityManager.SetComponentData(entities[i],
                    new UnitHealth
                    {
                        Current = unitDefinition.MaxHealth,
                        Max = unitDefinition.MaxHealth
                    });
            }

            _hasSpawned = true;

            UnityEngine.Debug.Log(
                $"Создано юнитов: {UNIT_COUNT}. " +
                $"Синяя команда: {blueCount}. Красная команда: {redCount}. " +
                $"БМП-1: {UNIT_COUNT}."
            );
        }


        private static void CopyWeaponProfileToUnit(
            EntityManager entityManager,
            Entity unit,
            int definitionId,
            float initialParentAngle,
            DynamicBuffer<UnitWeaponProfileData> profiles,
            DynamicBuffer<UnitWeaponProfileAmmoData> ammoProfiles,
            DynamicBuffer<UnitWeaponProfileFirePointData> firePoints)
        {
            DynamicBuffer<UnitWeaponState> weaponStates =
                entityManager.GetBuffer<UnitWeaponState>(unit);
            DynamicBuffer<UnitWeaponAmmoState> ammoStates = entityManager.GetBuffer<UnitWeaponAmmoState>(unit);
            DynamicBuffer<UnitWeaponFirePointState> unitFirePoints =
                entityManager.GetBuffer<UnitWeaponFirePointState>(unit);

            for (int i = 0; i < profiles.Length; i++)
            {
                UnitWeaponProfileData profile = profiles[i];
                if (profile.DefinitionId != definitionId)
                    continue;

                float initialWeaponAngle =
                    initialParentAngle + profile.RotationOffsetRadians;

                int unitAmmoStartIndex = ammoStates.Length;
                int unitAmmoCount = 0;
                for (int ammoIndex = 0; ammoIndex < ammoProfiles.Length; ammoIndex++)
                {
                    UnitWeaponProfileAmmoData ammo = ammoProfiles[ammoIndex];
                    if (ammo.DefinitionId != definitionId || ammo.SlotId != profile.SlotId) continue;
                    ammoStates.Add(new UnitWeaponAmmoState
                    {
                        SlotId = ammo.SlotId, AmmoId = ammo.AmmoId, RoundsRemaining = ammo.StartingRounds, TargetMask = ammo.TargetMask, Damage = ammo.Damage,
                        ProjectileSpeed = ammo.ProjectileSpeed, ProjectileType = ammo.ProjectileType,
                        MaxLifetime = ammo.MaxLifetime, MaxTravelDistance = ammo.MaxTravelDistance,
                        SpreadAngleRadians = ammo.SpreadAngleRadians, ExplosionRadius = ammo.ExplosionRadius,
                        FuseDelay = ammo.FuseDelay, ImpactBehavior = ammo.ImpactBehavior,
                        HitRadius = ammo.HitRadius, DetonateOnMiss = ammo.DetonateOnMiss
                    });
                    unitAmmoCount++;
                }

                weaponStates.Add(new UnitWeaponState
                {
                    SlotId = profile.SlotId,
                    ParentPart = profile.ParentPart,
                    MountOffset = profile.MountOffset,
                    RotationOffsetRadians = profile.RotationOffsetRadians,
                    HasSeparateMount = profile.HasSeparateMount,
                    AimIndependently = profile.AimIndependently,
                    TurnSpeedRadiansPerSecond = profile.TurnSpeedRadiansPerSecond,
                    CurrentAngleRadians = initialWeaponAngle,
                    DesiredAngleRadians = initialWeaponAngle,
                    Target = Entity.Null,
                    CooldownRemaining = 0f,
                    ShotSequence = 0,
                    AmmoStartIndex = unitAmmoStartIndex,
                    AmmoCount = unitAmmoCount,
                    AmmoCapacity = profile.AmmoCapacity,
                    SelectedAmmoIndex = -1,
                    ManualAmmoIndex = -1,
                    Damage = profile.Damage,
                    TargetPriority = profile.TargetPriority,
                    RequireStationary = profile.RequireStationary,
                    MinRange = profile.MinRange,
                    Range = profile.Range,
                    ReloadTime = profile.ReloadTime,
                    ProjectileSpeed = profile.ProjectileSpeed,
                    ProjectileType = profile.ProjectileType,
                    MaxLifetime = profile.MaxLifetime,
                    MaxTravelDistance = profile.MaxTravelDistance,
                    SpreadAngleRadians = profile.SpreadAngleRadians,
                    ExplosionRadius = profile.ExplosionRadius,
                    FuseDelay = profile.FuseDelay,
                    ImpactBehavior = profile.ImpactBehavior,
                    HitRadius = profile.HitRadius,
                    DetonateOnMiss = profile.DetonateOnMiss,
                    UseBurstFire = profile.UseBurstFire,
                    BurstSizeMin = profile.BurstSizeMin,
                    BurstSizeMax = profile.BurstSizeMax,
                    BurstShotInterval = profile.BurstShotInterval,
                    BurstPauseMin = profile.BurstPauseMin,
                    BurstPauseMax = profile.BurstPauseMax,
                    ShortBurstPauseMaxFactor = profile.ShortBurstPauseMaxFactor,
                    BurstShotsRemaining = 0,
                    BurstShotsTotal = 0
                });

                for (int pointIndex = 0; pointIndex < firePoints.Length; pointIndex++)
                {
                    UnitWeaponProfileFirePointData firePoint = firePoints[pointIndex];
                    if (firePoint.DefinitionId != definitionId || firePoint.SlotId != profile.SlotId)
                        continue;

                    unitFirePoints.Add(new UnitWeaponFirePointState
                    {
                        SlotId = firePoint.SlotId,
                        PointId = firePoint.PointId,
                        LocalPosition = firePoint.LocalPosition
                    });
                }
            }
        }

    }
}
