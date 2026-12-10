using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitAttackJob : IJobEntity
    {
        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> TeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        [ReadOnly]
        public ComponentLookup<UnitMovement> MovementLookup;

        public EntityCommandBuffer.ParallelWriter CommandBuffer;

        public float DeltaTime;

        public void Execute(
            Entity entity,
            [ChunkIndexInQuery] int sortKey,
            in UnitPosition attackerPosition,
            in UnitTeam attackerTeam,
            in UnitCurrentTarget currentTarget,
            in UnitWeaponStats weapon,
            ref UnitWeaponCooldown cooldown,
            ref UnitShotSequence shotSequence)
        {
            // Уменьшаем оставшееся время перезарядки.
            cooldown.Remaining = math.max(
                0f,
                cooldown.Remaining - DeltaTime
            );

            Entity target = currentTarget.Value;

            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !TeamLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                return;
            }

            // Не стреляем по союзникам и уничтоженным юнитам.
            if (TeamLookup[target].Value == attackerTeam.Value ||
                HealthLookup[target].Current <= 0f)
            {
                return;
            }

            float2 targetPosition = PositionLookup[target].Value;

            float2 delta =
                targetPosition - attackerPosition.Value;

            // Проверяем дальность оружия.
            if (math.lengthsq(delta) > weapon.Range * weapon.Range)
                return;

            if (cooldown.Remaining > 0f)
                return;

            // Получаем скорость цели.
            float2 targetVelocity = float2.zero;

            if (MovementLookup.HasComponent(target))
            {
                UnitMovement targetMovement =
                    MovementLookup[target];

                targetVelocity =
                    targetMovement.Direction * targetMovement.Speed;
            }

            // Рассчитываем направление с учётом упреждения.
            float2 direction = CalculateInterceptDirection(
                attackerPosition.Value,
                targetPosition,
                targetVelocity,
                weapon.ProjectileSpeed
            );

            // Добавляем воспроизводимый разброс.
            direction = ApplySpread(
                direction,
                weapon.SpreadAngleDegrees,
                entity.Index,
                shotSequence.Value
            );

            // Увеличиваем номер выстрела.
            shotSequence.Value++;

            // Создаём сущность снаряда.
            Entity projectile = CommandBuffer.CreateEntity(sortKey);

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileTag()
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectilePosition
                {
                    Value = attackerPosition.Value
                }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileDirection
                {
                    Value = direction
                }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileTarget
                {
                    Value = target
                }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileFlightState
                {
                    ElapsedTime = 0f,
                    TraveledDistance = 0f
                }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileStats
                {
                    Damage = weapon.Damage,
                    Speed = weapon.ProjectileSpeed,
                    Team = attackerTeam.Value,

                    Type = weapon.ProjectileType,

                    MaxLifetime = weapon.MaxLifetime,
                    MaxTravelDistance = weapon.MaxTravelDistance,

                    SpreadAngleDegrees = weapon.SpreadAngleDegrees,

                    ExplosionRadius = weapon.ExplosionRadius,
                    FuseDelay = weapon.FuseDelay,

                    GravityScale = weapon.GravityScale
                }
            );

            // Начинаем перезарядку оружия.
            cooldown.Remaining = weapon.ReloadTime;
        }

        private static float2 ApplySpread(
            float2 direction,
            float spreadAngleDegrees,
            int entityIndex,
            uint shotNumber)
        {
            direction = math.normalizesafe(direction);

            if (spreadAngleDegrees <= 0f ||
                math.lengthsq(direction) < 0.000001f)
            {
                return direction;
            }

            // Формируем детерминированное начальное значение.
            uint seed =
                (uint)entityIndex +
                shotNumber * 0x9E3779B9u;

            // Перемешиваем биты для получения псевдослучайного значения.
            seed ^= seed >> 16;
            seed *= 0x7FEB352Du;
            seed ^= seed >> 15;
            seed *= 0x846CA68Bu;
            seed ^= seed >> 16;

            // Переводим значение в диапазон от 0 до 1.
            float randomValue =
                (seed & 0x00FFFFFFu) / 16777215f;

            // Получаем угол отклонения в обе стороны.
            float randomAngle =
                (randomValue * 2f - 1f) *
                math.radians(spreadAngleDegrees);

            math.sincos(
                randomAngle,
                out float sin,
                out float cos
            );

            // Поворачиваем направление снаряда.
            return new float2(
                direction.x * cos - direction.y * sin,
                direction.x * sin + direction.y * cos
            );
        }

        private static float2 CalculateInterceptDirection(
            float2 attackerPosition,
            float2 targetPosition,
            float2 targetVelocity,
            float projectileSpeed)
        {
            float2 relativePosition =
                targetPosition - attackerPosition;

            float speed = math.max(0f, projectileSpeed);

            if (speed <= 0.0001f)
                return math.normalizesafe(relativePosition);

            float a =
                math.dot(targetVelocity, targetVelocity) -
                speed * speed;

            float b =
                2f * math.dot(relativePosition, targetVelocity);

            float c =
                math.dot(relativePosition, relativePosition);

            float interceptTime = -1f;

            if (math.abs(a) < 0.00001f)
            {
                if (math.abs(b) > 0.00001f)
                {
                    float candidate = -c / b;

                    if (candidate > 0f)
                        interceptTime = candidate;
                }
            }
            else
            {
                float discriminant = b * b - 4f * a * c;

                if (discriminant >= 0f)
                {
                    float sqrtDiscriminant =
                        math.sqrt(discriminant);

                    float t1 =
                        (-b - sqrtDiscriminant) / (2f * a);

                    float t2 =
                        (-b + sqrtDiscriminant) / (2f * a);

                    if (t1 > 0f && t2 > 0f)
                        interceptTime = math.min(t1, t2);
                    else if (t1 > 0f)
                        interceptTime = t1;
                    else if (t2 > 0f)
                        interceptTime = t2;
                }
            }

            if (interceptTime <= 0f)
                return math.normalizesafe(relativePosition);

            float2 interceptPosition =
                relativePosition + targetVelocity * interceptTime;

            return math.normalizesafe(interceptPosition);
        }
    }
}