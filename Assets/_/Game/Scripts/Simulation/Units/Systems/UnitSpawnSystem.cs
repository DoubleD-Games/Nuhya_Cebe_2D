using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct UnitSpawnSystem : ISystem
    {
        private const int UNIT_COUNT = 50;

        private const float DETECTION_RANGE = 5f;

        private const float UNIT_HEALTH = 100f;
        private const float WEAPON_RANGE = 4f;
        private const float WEAPON_RELOAD = 1f;

        private const int BLUE_TEAM = 0;
        private const int RED_TEAM = 1;

        private bool _hasSpawned;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<DefaultProjectileDefinitionTag>();
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_hasSpawned)
                return;

            if (!SystemAPI.HasSingleton<ProjectileDefinitionData>())
                return;

            ProjectileDefinitionData definition =
                SystemAPI.GetSingleton<ProjectileDefinitionData>();

            EntityManager entityManager = state.EntityManager;

            EntityArchetype archetype =
                entityManager.CreateArchetype(
                    typeof(UnitTag),
                    typeof(UnitPosition),
                    typeof(UnitMovement),
                    typeof(UnitMovementIntent),
                    typeof(UnitDetectionRange),
                    typeof(UnitTeam),
                    typeof(UnitDetectedTarget),
                    typeof(UnitCurrentTarget),
                    typeof(UnitHealth),
                    typeof(UnitWeaponStats),
                    typeof(UnitWeaponCooldown),
                    typeof(UnitShotSequence)
                );

            using NativeArray<Entity> entities =
                entityManager.CreateEntity(
                    archetype,
                    UNIT_COUNT,
                    Allocator.Temp
                );

            int gridWidth =
                (int)math.ceil(math.sqrt(UNIT_COUNT));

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

                int team = x < gridWidth / 2
                    ? BLUE_TEAM
                    : RED_TEAM;

                if (team == BLUE_TEAM)
                    blueCount++;
                else
                    redCount++;

                entityManager.SetComponentData(
                    entities[i],
                    new UnitPosition
                    {
                        Value = position
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitMovement
                    {
                        Direction = new float2(1f, 0f),
                        Speed = 2f
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitDetectionRange
                    {
                        Radius = DETECTION_RANGE
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitTeam
                    {
                        Value = team
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitCurrentTarget
                    {
                        Value = Entity.Null
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitHealth
                    {
                        Current = UNIT_HEALTH,
                        Max = UNIT_HEALTH
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitWeaponStats
                    {
                        Damage = definition.Damage,
                        Range = WEAPON_RANGE,
                        ReloadTime = WEAPON_RELOAD,
                        ProjectileSpeed = definition.Speed,

                        ProjectileType = definition.Type,

                        MaxLifetime = definition.MaxLifetime,
                        MaxTravelDistance = definition.MaxTravelDistance,

                        SpreadAngleDegrees = definition.SpreadAngleDegrees,

                        ExplosionRadius = definition.ExplosionRadius,
                        FuseDelay = definition.FuseDelay,

                        GravityScale = definition.GravityScale
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitWeaponCooldown
                    {
                        Remaining = 0f
                    }
                );

                entityManager.SetComponentData(
                    entities[i],
                    new UnitShotSequence
                    {
                        Value = 0
                    }
                );
            }

            _hasSpawned = true;

            UnityEngine.Debug.Log(
                $"Создано юнитов: {UNIT_COUNT}. " +
                $"Синяя команда: {blueCount}. " +
                $"Красная команда: {redCount}. " +
                $"Тип боеприпаса: {definition.Type}. " +
                $"Урон: {definition.Damage}. " +
                $"Скорость снаряда: {definition.Speed}. " +
                $"Разброс: {definition.SpreadAngleDegrees} градусов."
            );
        }
    }
}
