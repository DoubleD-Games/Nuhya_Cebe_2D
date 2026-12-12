using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    [BurstCompile]
    public partial struct ProjectileMovementJob : IJobEntity
    {
        private const float HIT_RADIUS = 0.35f;
        private const float HIT_HEIGHT = 0.35f;
        private const float STANDARD_GRAVITY = 9.81f;
        private const float EPSILON = 0.000001f;

        [ReadOnly]
        public ComponentLookup<UnitPosition> UnitPositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> UnitTeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> UnitHealthLookup;

        [ReadOnly]
        public ComponentLookup<UnitMovement> UnitMovementLookup;

        public EntityCommandBuffer.ParallelWriter CommandBuffer;

        public float DeltaTime;

        public void Execute(
            Entity projectileEntity,
            [ChunkIndexInQuery] int sortKey,
            ref ProjectilePosition projectilePosition,
            ref ProjectileFlightState flightState,
            in ProjectileDirection projectileDirection,
            in ProjectileTarget projectileTarget,
            in ProjectileStats projectileStats)
        {
            float deltaTime = math.max(0f, DeltaTime);

            // Обрабатываем снаряд, который уже попал в цель.
            // Проверку существования цели после попадания не выполняем.
            if (flightState.HasImpacted != 0)
            {
                flightState.FuseRemaining -= deltaTime;

                if (flightState.FuseRemaining <= 0f)
                {
                    CreateExplosionEvent(
                        sortKey,
                        projectilePosition.Value,
                        projectileStats
                    );

                    CommandBuffer.DestroyEntity(
                        sortKey,
                        projectileEntity
                    );
                }

                return;
            }

            Entity target = projectileTarget.Value;

            // Проверяем доступность цели.
            if (target == Entity.Null ||
                !UnitPositionLookup.HasComponent(target) ||
                !UnitTeamLookup.HasComponent(target) ||
                !UnitHealthLookup.HasComponent(target))
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Не допускаем попадания по союзникам.
            if (UnitTeamLookup[target].Value == projectileStats.Team)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Не продолжаем полёт к уничтоженной цели.
            if (UnitHealthLookup[target].Current <= 0f)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            float maxLifetime =
                math.max(0f, projectileStats.MaxLifetime);

            float maxTravelDistance =
                math.max(0f, projectileStats.MaxTravelDistance);

            // Проверяем время полёта.
            if (maxLifetime > 0f &&
                flightState.ElapsedTime >= maxLifetime)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Проверяем дальность полёта.
            if (maxTravelDistance > 0f &&
                flightState.TraveledDistance >= maxTravelDistance)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Ограничиваем время оставшимся временем жизни.
            if (maxLifetime > 0f)
            {
                float remainingLifetime =
                    maxLifetime - flightState.ElapsedTime;

                deltaTime = math.min(
                    deltaTime,
                    math.max(0f, remainingLifetime)
                );
            }

            float speed = math.max(0f, projectileStats.Speed);

            // Ограничиваем время оставшейся дальностью.
            if (maxTravelDistance > 0f && speed > EPSILON)
            {
                float remainingDistance =
                    maxTravelDistance - flightState.TraveledDistance;

                if (remainingDistance <= EPSILON)
                {
                    CommandBuffer.DestroyEntity(
                        sortKey,
                        projectileEntity
                    );

                    return;
                }

                float remainingDistanceTime =
                    remainingDistance / speed;

                deltaTime = math.min(
                    deltaTime,
                    remainingDistanceTime
                );
            }

            float2 startPosition = projectilePosition.Value;
            float2 targetPosition = UnitPositionLookup[target].Value;

            // Получаем скорость цели.
            float2 targetVelocity = float2.zero;

            if (UnitMovementLookup.HasComponent(target))
            {
                UnitMovement movement =
                    UnitMovementLookup[target];

                targetVelocity =
                    movement.Direction * movement.Speed;
            }

            // Рассчитываем положение цели в начале интервала.
            float2 previousTargetPosition =
                targetPosition - targetVelocity * deltaTime;

            // Направление снаряда остаётся постоянным.
            float2 direction =
                math.normalizesafe(projectileDirection.Value);

            if (math.lengthsq(direction) < EPSILON)
            {
                direction = math.normalizesafe(
                    targetPosition - startPosition
                );
            }

            float travelDistance = speed * deltaTime;

            float2 endPosition =
                startPosition + direction * travelDistance;

            float gravity =
                STANDARD_GRAVITY * math.max(0f, projectileStats.GravityScale);

            float startHeight = math.max(0f, flightState.Height);
            float startVerticalVelocity = flightState.VerticalVelocity;

            // Рассчитываем относительную траекторию на игровой плоскости.
            float2 relativeStart =
                startPosition - previousTargetPosition;

            float2 relativeEnd =
                endPosition - targetPosition;

            float2 relativeSegment =
                relativeEnd - relativeStart;

            float segmentLengthSq =
                math.lengthsq(relativeSegment);

            float closestPointFactor = 0f;

            if (segmentLengthSq > EPSILON)
            {
                closestPointFactor = math.clamp(
                    -math.dot(relativeStart, relativeSegment) /
                    segmentLengthSq,
                    0f,
                    1f
                );
            }

            float2 closestRelativePoint =
                relativeStart +
                relativeSegment * closestPointFactor;

            float distanceSq =
                math.lengthsq(closestRelativePoint);

            // Проверяем высоту снаряда в точке ближайшего сближения с целью.
            float closestPointTime =
                deltaTime * closestPointFactor;

            float heightAtClosestPoint =
                startHeight +
                startVerticalVelocity * closestPointTime -
                0.5f * gravity *
                closestPointTime * closestPointTime;

            bool isAtTargetHeight =
                math.abs(heightAtClosestPoint) <= HIT_HEIGHT;

            // Попадание возможно только рядом с целью и на уровне земли.
            if (distanceSq <= HIT_RADIUS * HIT_RADIUS &&
                isAtTargetHeight)
            {
                float2 impactPosition =
                    startPosition +
                    (endPosition - startPosition) *
                    closestPointFactor;

                float explosionRadius =
                    math.max(0f, projectileStats.ExplosionRadius);

                float fuseDelay =
                    math.max(0f, projectileStats.FuseDelay);

                // Взрывной боеприпас.
                if (explosionRadius > 0f)
                {
                    // Запускаем задержку детонации после контакта с поверхностью.
                    if (fuseDelay > 0f)
                    {
                        projectilePosition.Value = impactPosition;

                        flightState.Height = 0f;
                        flightState.VerticalVelocity = 0f;
                        flightState.HasImpacted = 1;
                        flightState.FuseRemaining = fuseDelay;

                        return;
                    }

                    // Мгновенная детонация.
                    CreateExplosionEvent(
                        sortKey,
                        impactPosition,
                        projectileStats
                    );
                }
                else
                {
                    // Обычное прямое попадание.
                    Entity damageEvent =
                        CommandBuffer.CreateEntity(sortKey);

                    CommandBuffer.AddComponent(
                        sortKey,
                        damageEvent,
                        new ProjectileDamageEvent
                        {
                            Target = target,
                            Damage = projectileStats.Damage,
                            Team = projectileStats.Team
                        }
                    );
                }

                CommandBuffer.DestroyEntity(
                    sortKey,
                    projectileEntity
                );

                return;
            }

            // Обновляем горизонтальное и вертикальное состояние полёта.
            projectilePosition.Value = endPosition;

            float nextHeight =
                startHeight +
                startVerticalVelocity * deltaTime -
                0.5f * gravity * deltaTime * deltaTime;

            float nextVerticalVelocity =
                startVerticalVelocity - gravity * deltaTime;

            // Не позволяем снаряду уходить под игровую плоскость.
            if (nextHeight <= 0f)
            {
                nextHeight = 0f;
                nextVerticalVelocity = 0f;
            }

            flightState.Height = nextHeight;
            flightState.VerticalVelocity = nextVerticalVelocity;

            flightState.ElapsedTime += deltaTime;
            flightState.TraveledDistance += travelDistance;

            // Уничтожаем снаряд при достижении ограничений.
            bool lifetimeExpired =
                maxLifetime > 0f &&
                flightState.ElapsedTime >= maxLifetime - EPSILON;

            bool distanceExpired =
                maxTravelDistance > 0f &&
                flightState.TraveledDistance >=
                maxTravelDistance - EPSILON;

            if (lifetimeExpired || distanceExpired)
            {
                CommandBuffer.DestroyEntity(
                    sortKey,
                    projectileEntity
                );
            }
        }

        // Создаёт событие взрыва.
        private void CreateExplosionEvent(
            int sortKey,
            float2 position,
            ProjectileStats stats)
        {
            Entity explosionEvent =
                CommandBuffer.CreateEntity(sortKey);

            CommandBuffer.AddComponent(
                sortKey,
                explosionEvent,
                new ProjectileExplosionEvent
                {
                    Position = position,
                    Damage = stats.Damage,
                    Radius = math.max(0f, stats.ExplosionRadius),
                    Team = stats.Team
                }
            );
        }
    }
}