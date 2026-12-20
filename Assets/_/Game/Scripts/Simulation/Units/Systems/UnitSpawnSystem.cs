using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Testing;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct UnitSpawnSystem : ISystem
    {
        private const int UNIT_COUNT = 50;
        private const int BLUE_TEAM = 0;
        private const int RED_TEAM = 1;

        private bool _hasSpawned;
        private EntityQuery _testLabModeQuery;
        private EntityQuery _weaponProfileCatalogQuery;
        private EntityQuery _unitDefinitionCatalogQuery;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<DefaultProjectileDefinitionTag>();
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

            Entity catalogEntity =
                SystemAPI.GetSingletonEntity<DefaultProjectileDefinitionTag>();

            DynamicBuffer<ProjectileDefinitionData> definitions =
                state.EntityManager.GetBuffer<ProjectileDefinitionData>(
                    catalogEntity,
                    true
                );

            if (!TryGetDefinition(
                    definitions,
                    (int)ProjectileType.Bullet,
                    out ProjectileDefinitionData defaultDefinition) ||
                !TryGetDefinition(
                    definitions,
                    (int)ProjectileType.TankShell,
                    out _) ||
                !TryGetDefinition(
                    definitions,
                    (int)ProjectileType.ArtilleryShell,
                    out _) ||
                !TryGetDefinition(
                    definitions,
                    (int)ProjectileType.Grenade,
                    out _))
            {
                UnityEngine.Debug.LogError(
                    "В ECS-каталоге отсутствует одна или несколько конфигураций боеприпасов."
                );

                return;
            }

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

            for (int roleIndex = 0; roleIndex < 6; roleIndex++)
            {
                if (!UnitDefinitionCatalogUtility.TryGetUniqueByRole(
                    unitDefinitions,
                    (UnitRole)roleIndex,
                    out _))
                {
                    UnityEngine.Debug.LogError(
                        $"Для роли {(UnitRole)roleIndex} должен быть назначен ровно один игровой профиль."
                    );
                    return;
                }
            }

            bool hasWeaponProfileCatalog = !_weaponProfileCatalogQuery.IsEmptyIgnoreFilter;
            DynamicBuffer<UnitWeaponProfileData> weaponProfiles = default;
            DynamicBuffer<UnitWeaponProfileFirePointData> profileFirePoints = default;

            if (hasWeaponProfileCatalog)
            {
                Entity weaponCatalogEntity = _weaponProfileCatalogQuery.GetSingletonEntity();
                weaponProfiles = entityManager.GetBuffer<UnitWeaponProfileData>(
                    weaponCatalogEntity,
                    true
                );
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
                    typeof(UnitWeaponStats),
                    typeof(UnitWeaponCooldown),
                    typeof(UnitShotSequence),
                    typeof(UnitTurretState),
                    typeof(UnitWeaponState),
                    typeof(UnitWeaponFirePointState)
                );

            using NativeArray<Entity> entities =
                entityManager.CreateEntity(archetype, UNIT_COUNT, Allocator.Temp);

            int gridWidth = (int)math.ceil(math.sqrt(UNIT_COUNT));
            int blueCount = 0;
            int redCount = 0;
            int[] roleCounts = new int[6];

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

                UnitRole role = (UnitRole)(i % 6);
                roleCounts[(int)role]++;

                if (!UnitDefinitionCatalogUtility.TryGetUniqueByRole(
                    unitDefinitions,
                    role,
                    out UnitDefinitionData unitDefinition))
                    continue;

                int projectileType = GetProjectileTypeForRole(role);

                if (!TryGetDefinition(
                    definitions,
                    projectileType,
                    out ProjectileDefinitionData definition))
                {
                    definition = defaultDefinition;
                }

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
                    : (int)role;
                entityManager.SetComponentData(entities[i],
                    new UnitVisualProfileId { Value = visualProfileId });

                if (hasWeaponProfileCatalog)
                {
                    CopyWeaponProfileToUnit(
                        entityManager,
                        entities[i],
                        visualProfileId,
                        initialTurretAngle,
                        weaponProfiles,
                        profileFirePoints
                    );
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
                entityManager.SetComponentData(entities[i],
                    new UnitWeaponStats
                    {
                        Damage = definition.Damage * unitDefinition.DamageMultiplier,
                        Range = unitDefinition.WeaponRange,
                        ReloadTime = unitDefinition.ReloadTime,
                        ProjectileSpeed = definition.Speed,
                        ProjectileType = definition.Type,
                        MaxLifetime = definition.MaxLifetime,
                        MaxTravelDistance = definition.MaxTravelDistance,
                        SpreadAngleDegrees = definition.SpreadAngleDegrees,
                        ExplosionRadius = definition.ExplosionRadius,
                        FuseDelay = definition.FuseDelay,
                        GravityScale = definition.GravityScale
                    });
                entityManager.SetComponentData(entities[i],
                    new UnitWeaponCooldown { Remaining = 0f });
                entityManager.SetComponentData(entities[i],
                    new UnitShotSequence { Value = 0 });
            }

            _hasSpawned = true;

            UnityEngine.Debug.Log(
                $"Создано юнитов: {UNIT_COUNT}. " +
                $"Синяя команда: {blueCount}. Красная команда: {redCount}. " +
                $"Танки: {roleCounts[(int)UnitRole.Armor]}. " +
                $"Пехота: {roleCounts[(int)UnitRole.Infantry]}. " +
                $"БМП: {roleCounts[(int)UnitRole.InfantryFightingVehicle]}. " +
                $"Разведка: {roleCounts[(int)UnitRole.Recon]}. " +
                $"Огневая поддержка: {roleCounts[(int)UnitRole.FireSupport]}. " +
                $"Поддержка: {roleCounts[(int)UnitRole.Support]}."
            );
        }


        private static void CopyWeaponProfileToUnit(
            EntityManager entityManager,
            Entity unit,
            int profileId,
            float initialParentAngle,
            DynamicBuffer<UnitWeaponProfileData> profiles,
            DynamicBuffer<UnitWeaponProfileFirePointData> firePoints)
        {
            DynamicBuffer<UnitWeaponState> weaponStates =
                entityManager.GetBuffer<UnitWeaponState>(unit);
            DynamicBuffer<UnitWeaponFirePointState> unitFirePoints =
                entityManager.GetBuffer<UnitWeaponFirePointState>(unit);

            for (int i = 0; i < profiles.Length; i++)
            {
                UnitWeaponProfileData profile = profiles[i];
                if (profile.ProfileId != profileId)
                    continue;

                float initialWeaponAngle =
                    initialParentAngle + profile.RotationOffsetRadians;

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
                    Damage = profile.Damage,
                    Range = profile.Range,
                    ReloadTime = profile.ReloadTime,
                    ProjectileSpeed = profile.ProjectileSpeed,
                    ProjectileType = profile.ProjectileType,
                    MaxLifetime = profile.MaxLifetime,
                    MaxTravelDistance = profile.MaxTravelDistance,
                    SpreadAngleRadians = profile.SpreadAngleRadians,
                    ExplosionRadius = profile.ExplosionRadius,
                    FuseDelay = profile.FuseDelay,
                    GravityScale = profile.GravityScale,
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
                    if (firePoint.ProfileId != profileId || firePoint.SlotId != profile.SlotId)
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

        private static int GetProjectileTypeForRole(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Armor:
                case UnitRole.InfantryFightingVehicle:
                    return (int)ProjectileType.TankShell;

                case UnitRole.FireSupport:
                    return (int)ProjectileType.ArtilleryShell;

                case UnitRole.Infantry:
                case UnitRole.Recon:
                case UnitRole.Support:
                default:
                    return (int)ProjectileType.Bullet;
            }
        }

        private static bool TryGetDefinition(
            DynamicBuffer<ProjectileDefinitionData> definitions,
            int type,
            out ProjectileDefinitionData definition)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                if (definitions[i].Type != type)
                    continue;

                definition = definitions[i];
                return true;
            }

            definition = default;
            return false;
        }
    }
}