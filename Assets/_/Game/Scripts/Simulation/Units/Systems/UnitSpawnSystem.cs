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

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<DefaultProjectileDefinitionTag>();
            _testLabModeQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTestLabModeTag>()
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

            EntityManager entityManager = state.EntityManager;

            EntityArchetype archetype =
                entityManager.CreateArchetype(
                    typeof(UnitTag),
                    typeof(UnitPosition),
                    typeof(UnitMovement),
                    typeof(UnitMovementIntent),
                    typeof(UnitMovementConfiguration),
                    typeof(UnitMovementState),
                    typeof(UnitTurretConfiguration),
                    typeof(UnitTurretState),
                    typeof(UnitDetectionRange),
                    typeof(UnitTeam),
                    typeof(UnitRoleComponent),
                    typeof(UnitDetectedTarget),
                    typeof(UnitCurrentTarget),
                    typeof(UnitHealth),
                    typeof(UnitWeaponStats),
                    typeof(UnitWeaponCooldown),
                    typeof(UnitShotSequence)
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

                GetRoleStats(
                    role,
                    out float speed,
                    out float detectionRange,
                    out float health,
                    out float weaponRange,
                    out float damageMultiplier,
                    out float reloadTime
                );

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
                UnitMovementType movementType =
                    UnitMovementConfigurationFactory.GetDefaultTypeForRole(role);

                entityManager.SetComponentData(entities[i],
                    new UnitMovement
                    {
                        Direction = float2.zero,
                        Speed = 0f
                    });

                entityManager.SetComponentData(entities[i],
                    UnitMovementConfigurationFactory.Create(movementType, speed));

                entityManager.SetComponentData(entities[i],
                    new UnitMovementState
                    {
                        Heading = UnitMovementConfigurationFactory.GetInitialHeading(),
                        CurrentSpeed = 0f,
                        AngularVelocity = 0f
                    });
                float2 initialHeading =
                    UnitMovementConfigurationFactory.GetInitialHeading();

                entityManager.SetComponentData(entities[i],
                    new UnitTurretConfiguration
                    {
                        MaxTurnSpeed = GetTurretTurnSpeed(role),
                        MountOffset = float2.zero
                    });
                entityManager.SetComponentData(entities[i],
                    new UnitTurretState
                    {
                        Heading = initialHeading,
                        PreviousBodyHeading = initialHeading
                    });

                entityManager.SetComponentData(entities[i],
                    new UnitDetectionRange { Radius = detectionRange });
                entityManager.SetComponentData(entities[i],
                    new UnitTeam { Value = team });
                entityManager.SetComponentData(entities[i],
                    new UnitRoleComponent { Value = role });
                entityManager.SetComponentData(entities[i],
                    new UnitCurrentTarget { Value = Entity.Null });
                entityManager.SetComponentData(entities[i],
                    new UnitHealth { Current = health, Max = health });
                entityManager.SetComponentData(entities[i],
                    new UnitWeaponStats
                    {
                        Damage = definition.Damage * damageMultiplier,
                        Range = weaponRange,
                        ReloadTime = reloadTime,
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

        private static float GetTurretTurnSpeed(UnitRole role)
        {
            // Значения задаются в радианах в секунду и пока служат игровыми настройками прототипа.
            switch (role)
            {
                case UnitRole.Armor:
                    return math.radians(120f);
                case UnitRole.InfantryFightingVehicle:
                    return math.radians(150f);
                case UnitRole.FireSupport:
                    return math.radians(60f);
                case UnitRole.Recon:
                case UnitRole.Support:
                    return math.radians(90f);
                case UnitRole.Infantry:
                default:
                    return 0f;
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

        private static void GetRoleStats(
            UnitRole role,
            out float speed,
            out float detectionRange,
            out float health,
            out float weaponRange,
            out float damageMultiplier,
            out float reloadTime)
        {
            switch (role)
            {
                case UnitRole.Armor:
                    speed = 1.5f; detectionRange = 6f; health = 240f;
                    weaponRange = 6f; damageMultiplier = 2f; reloadTime = 1.8f;
                    break;
                case UnitRole.Infantry:
                    speed = 2f; detectionRange = 5f; health = 100f;
                    weaponRange = 4f; damageMultiplier = 1f; reloadTime = 1f;
                    break;
                case UnitRole.InfantryFightingVehicle:
                    speed = 2.1f; detectionRange = 6f; health = 160f;
                    weaponRange = 4.5f; damageMultiplier = 1.4f; reloadTime = 1.1f;
                    break;
                case UnitRole.Recon:
                    speed = 3.2f; detectionRange = 8f; health = 70f;
                    weaponRange = 3f; damageMultiplier = 0.7f; reloadTime = 0.8f;
                    break;
                case UnitRole.FireSupport:
                    speed = 1.25f; detectionRange = 7f; health = 90f;
                    weaponRange = 8f; damageMultiplier = 2.5f; reloadTime = 2.5f;
                    break;
                case UnitRole.Support:
                    speed = 1.7f; detectionRange = 5f; health = 120f;
                    weaponRange = 3.5f; damageMultiplier = 0.8f; reloadTime = 1.4f;
                    break;
                default:
                    speed = 2f; detectionRange = 5f; health = 100f;
                    weaponRange = 4f; damageMultiplier = 1f; reloadTime = 1f;
                    break;
            }
        }
    }
}