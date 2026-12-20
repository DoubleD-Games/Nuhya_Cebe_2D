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
        private const float HIT_HEIGHT_RADIUS = 0.45f;
        private const float GRAVITY_ACCELERATION = 9.81f;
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

                    CommandBuffer.DestroyEntity(sortKey, projectileEntity);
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

            // Не допускаем попадания по союзникам и уничтоженным целям.
            if (UnitTeamLookup[target].Value == projectileStats.Team ||
                UnitHealthLookup[target].Current <= 0f)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            float maxLifetime = math.max(0f, projectileStats.MaxLifetime);
            float maxTravelDistance = math.max(0f, projectileStats.MaxTravelDistance);

            if (maxLifetime > 0f && flightState.ElapsedTime >= maxLifetime)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            if (maxTravelDistance > 0f &&
                flightState.TraveledDistance >= maxTravelDistance)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Ограничиваем шаг оставшимся временем жизни снаряда.
            if (maxLifetime > 0f)
            {
                float remainingLifetime = maxLifetime - flightState.ElapsedTime;
                deltaTime = math.min(deltaTime, math.max(0f, remainingLifetime));
            }

            float speed = math.max(0f, projectileStats.Speed);

            // Ограничиваем шаг оставшейся дальностью.
            if (maxTravelDistance > 0f && speed > EPSILON)
            {
                float remainingDistance =
                    maxTravelDistance - flightState.TraveledDistance;

                if (remainingDistance <= EPSILON)
                {
                    CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                    return;
                }

                deltaTime = math.min(deltaTime, remainingDistance / speed);
            }

            float2 startPosition = projectilePosition.Value;
            float2 targetPosition = UnitPositionLookup[target].Value;

            // Учитываем перемещение цели при проверке пересечения траекторий.
            float2 targetVelocity = float2.zero;

            if (UnitMovementLookup.HasComponent(target))
            {
                UnitMovement movement = UnitMovementLookup[target];
                targetVelocity = movement.Direction * movement.Speed;
            }

            float2 previousTargetPosition =
                targetPosition - targetVelocity * deltaTime;

            // Направление задаётся в момент выстрела и не меняется в полёте.
            float2 direction = math.normalizesafe(projectileDirection.Value);

            if (math.lengthsq(direction) < EPSILON)
            {
                direction = math.normalizesafe(targetPosition - startPosition);
            }

            float travelDistance = speed * deltaTime;
            float2 endPosition = startPosition + direction * travelDistance;

            // Рассчитываем вертикальное движение отдельно от игровой плоскости.
            float gravity = GRAVITY_ACCELERATION * math.max(0f, projectileStats.GravityScale);
            float startHeight = math.max(0f, flightState.Height);
            float startVerticalVelocity = flightState.VerticalVelocity;
            float endHeight = startHeight +
                startVerticalVelocity * deltaTime -
                0.5f * gravity * deltaTime * deltaTime;
            float endVerticalVelocity = startVerticalVelocity - gravity * deltaTime;

            // Проверяем минимальное расстояние между траекторией снаряда
            // и перемещением цели за текущий шаг симуляции.
            float2 relativeStart = startPosition - previousTargetPosition;
            float2 relativeEnd = endPosition - targetPosition;
            float2 relativeSegment = relativeEnd - relativeStart;

            float segmentLengthSq = math.lengthsq(relativeSegment);
            float closestPointFactor = 0f;

            if (segmentLengthSq > EPSILON)
            {
                closestPointFactor = math.clamp(
                    -math.dot(relativeStart, relativeSegment) / segmentLengthSq,
                    0f,
                    1f
                );
            }

            float2 closestRelativePoint =
                relativeStart + relativeSegment * closestPointFactor;

            float distanceSq = math.lengthsq(closestRelativePoint);

            float heightAtClosestPoint =
                startHeight +
                startVerticalVelocity * deltaTime * closestPointFactor -
                0.5f * gravity * deltaTime * deltaTime *
                closestPointFactor * closestPointFactor;

            if (distanceSq <= HIT_RADIUS * HIT_RADIUS &&
                heightAtClosestPoint <= HIT_HEIGHT_RADIUS)
            {
                float2 impactPosition =
                    startPosition +
                    (endPosition - startPosition) * closestPointFactor;

                float explosionRadius =
                    math.max(0f, projectileStats.ExplosionRadius);

                float fuseDelay =
                    math.max(0f, projectileStats.FuseDelay);

                if (explosionRadius > 0f)
                {
                    // Боеприпас с задержкой остаётся в точке контакта до подрыва.
                    if (fuseDelay > 0f)
                    {
                        projectilePosition.Value = impactPosition;
                        flightState.Height = 0f;
                        flightState.VerticalVelocity = 0f;
                        flightState.HasImpacted = 1;
                        flightState.FuseRemaining = fuseDelay;
                        return;
                    }

                    CreateExplosionEvent(sortKey, impactPosition, projectileStats);
                }
                else
                {
                    Entity damageEvent = CommandBuffer.CreateEntity(sortKey);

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

                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // При баллистическом полёте завершаем движение в момент касания земли.
            // Это позволяет снаряду перелететь цель по горизонтали только в пределах
            // рассчитанной дуги, а затем взорваться в фактической точке падения.
            bool reachedGround =
                gravity > EPSILON &&
                startHeight > 0f &&
                endHeight <= 0f &&
                endVerticalVelocity < 0f;

            if (reachedGround)
            {
                float groundFactor = math.clamp(
                    startHeight / math.max(EPSILON, startHeight - endHeight),
                    0f,
                    1f
                );

                float2 groundPosition =
                    startPosition +
                    (endPosition - startPosition) * groundFactor;

                projectilePosition.Value = groundPosition;
                flightState.Height = 0f;
                flightState.VerticalVelocity = 0f;

                if (projectileStats.ExplosionRadius > 0f)
                    CreateExplosionEvent(sortKey, groundPosition, projectileStats);

                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                return;
            }

            // Для прямолинейных боеприпасов сохраняем завершение полёта
            // при пересечении плоскости выбранной цели.
            if (gravity <= EPSILON)
            {
                float endAlongShot = math.dot(relativeEnd, direction);
                bool passedTarget = endAlongShot >= -EPSILON;

                if (passedTarget)
                {
                    float2 missPosition =
                        startPosition +
                        (endPosition - startPosition) * closestPointFactor;

                    if (projectileStats.ExplosionRadius > 0f)
                        CreateExplosionEvent(sortKey, missPosition, projectileStats);

                    CommandBuffer.DestroyEntity(sortKey, projectileEntity);
                    return;
                }
            }

            projectilePosition.Value = endPosition;
            flightState.Height = math.max(0f, endHeight);
            flightState.VerticalVelocity = gravity > EPSILON
                ? endVerticalVelocity
                : 0f;

            flightState.ElapsedTime += deltaTime;
            flightState.TraveledDistance += travelDistance;

            bool lifetimeExpired =
                maxLifetime > 0f &&
                flightState.ElapsedTime >= maxLifetime - EPSILON;

            bool distanceExpired =
                maxTravelDistance > 0f &&
                flightState.TraveledDistance >= maxTravelDistance - EPSILON;

            if (lifetimeExpired || distanceExpired)
            {
                CommandBuffer.DestroyEntity(sortKey, projectileEntity);
            }
        }

        // Создаёт событие взрыва.
        private void CreateExplosionEvent(
            int sortKey,
            float2 position,
            ProjectileStats stats)
        {
            Entity explosionEvent = CommandBuffer.CreateEntity(sortKey);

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