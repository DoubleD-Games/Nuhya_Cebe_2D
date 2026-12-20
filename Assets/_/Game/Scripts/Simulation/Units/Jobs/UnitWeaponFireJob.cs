using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет наведение и выполняет стрельбу каждой отдельной оружейной установки.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitWeaponFireJob : IJobEntity
    {
        private const float EPSILON = 0.000001f;
        private const float AIM_TOLERANCE_RADIANS = 0.05235988f;
        private const float MOVEMENT_SPEED_EPSILON = 0.05f;

        [ReadOnly] public ComponentLookup<UnitPosition> PositionLookup;
        [ReadOnly] public ComponentLookup<UnitTeam> TeamLookup;
        [ReadOnly] public ComponentLookup<UnitHealth> HealthLookup;
        [ReadOnly] public ComponentLookup<UnitMovement> MovementLookup;

        public EntityCommandBuffer.ParallelWriter CommandBuffer;
        public float DeltaTime;

        public void Execute(
            Entity entity,
            [ChunkIndexInQuery] int sortKey,
            in UnitPosition unitPosition,
            in UnitTeam unitTeam,
            in UnitMovementState movementState,
            in UnitCurrentTarget currentTarget,
            ref UnitTurretState turretState,
            DynamicBuffer<UnitWeaponState> weapons,
            DynamicBuffer<UnitWeaponFirePointState> firePoints)
        {
            float deltaTime = math.max(0f, DeltaTime);
            float bodyAngle = math.atan2(
                movementState.Heading.y,
                movementState.Heading.x
            );

            // Основное орудие башни задаёт направление башни своим собственным выбранным противником.
            // Это не позволяет башне сопровождать одну цель, а главному орудию стрелять в другую.
            Entity turretAimTarget = currentTarget.Value;

            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
            {
                UnitWeaponState candidateWeapon = weapons[weaponIndex];

                if (candidateWeapon.AimIndependently == 0 &&
                    candidateWeapon.ParentPart == UnitWeaponParentPart.Turret &&
                    IsValidEnemy(candidateWeapon.Target, unitTeam.Value))
                {
                    turretAimTarget = candidateWeapon.Target;
                    break;
                }
            }

            // Поворачиваем башню в ECS, чтобы симуляция и отрисовка использовали один угол.
            float desiredTurretAngle = bodyAngle;
            bool hasTurretTarget = IsValidEnemy(turretAimTarget, unitTeam.Value);

            if (hasTurretTarget)
            {
                float2 turretAim = PositionLookup[turretAimTarget].Value - unitPosition.Value;
                if (math.lengthsq(turretAim) > EPSILON)
                    desiredTurretAngle = math.atan2(turretAim.y, turretAim.x);
            }

            float turretDelta = math.atan2(
                math.sin(desiredTurretAngle - turretState.CurrentAngleRadians),
                math.cos(desiredTurretAngle - turretState.CurrentAngleRadians)
            );

            float maxTurretTurn = math.max(
                0f,
                turretState.TurnSpeedRadiansPerSecond * deltaTime
            );

            turretState.CurrentAngleRadians += math.clamp(
                turretDelta,
                -maxTurretTurn,
                maxTurretTurn
            );

            turretState.DesiredAngleRadians = desiredTurretAngle;
            turretState.HasTarget = (byte)(hasTurretTarget ? 1 : 0);

            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
            {
                UnitWeaponState weapon = weapons[weaponIndex];

                float parentAngle = weapon.ParentPart == UnitWeaponParentPart.Turret
                    ? turretState.CurrentAngleRadians
                    : bodyAngle;

                float2 mountOffset = weapon.HasSeparateMount != 0
                    ? RotateSpriteLocal(weapon.MountOffset, parentAngle)
                    : float2.zero;

                float2 weaponPivot = unitPosition.Value + mountOffset;
                float parentWeaponAngle = parentAngle + weapon.RotationOffsetRadians;

                Entity target = weapon.Target;
                bool hasValidTarget = IsValidEnemy(target, unitTeam.Value);

                float desiredAngle = parentWeaponAngle;

                if (weapon.AimIndependently != 0 && hasValidTarget)
                {
                    float2 aimDirection = PositionLookup[target].Value - weaponPivot;
                    if (math.lengthsq(aimDirection) > EPSILON)
                        desiredAngle = math.atan2(aimDirection.y, aimDirection.x);
                }

                weapon.DesiredAngleRadians = desiredAngle;

                if (weapon.AimIndependently != 0)
                {
                    float angleDelta = math.atan2(
                        math.sin(desiredAngle - weapon.CurrentAngleRadians),
                        math.cos(desiredAngle - weapon.CurrentAngleRadians)
                    );

                    float maxTurn = math.max(
                        0f,
                        weapon.TurnSpeedRadiansPerSecond * deltaTime
                    );

                    weapon.CurrentAngleRadians += math.clamp(
                        angleDelta,
                        -maxTurn,
                        maxTurn
                    );
                }
                else
                {
                    weapon.CurrentAngleRadians = parentWeaponAngle;
                }

                weapon.CooldownRemaining = math.max(
                    0f,
                    weapon.CooldownRemaining - deltaTime
                );

                if (weapon.UseBurstFire == 0)
                {
                    weapon.BurstShotsRemaining = 0;
                    weapon.BurstShotsTotal = 0;
                }

                bool isMoving = math.abs(movementState.CurrentSpeed) > MOVEMENT_SPEED_EPSILON;
                bool movementBlocksFire = weapon.RequireStationary != 0 && isMoving;

                if (!hasValidTarget || movementBlocksFire || weapon.CooldownRemaining > 0f ||
                    weapon.ProjectileSpeed <= EPSILON)
                {
                    weapons[weaponIndex] = weapon;
                    continue;
                }

                // Не выпускаем снаряд, пока ствол действительно не довернулся к своей цели.
                // Для неподвижной установки проверка также учитывает направление корпуса.
                float2 targetAim = PositionLookup[target].Value - weaponPivot;
                if (math.lengthsq(targetAim) <= EPSILON)
                {
                    weapons[weaponIndex] = weapon;
                    continue;
                }

                float targetAimAngle = math.atan2(targetAim.y, targetAim.x);
                float aimError = math.atan2(
                    math.sin(targetAimAngle - weapon.CurrentAngleRadians),
                    math.cos(targetAimAngle - weapon.CurrentAngleRadians)
                );

                if (math.abs(aimError) > AIM_TOLERANCE_RADIANS)
                {
                    weapons[weaponIndex] = weapon;
                    continue;
                }

                if (weapon.UseBurstFire != 0 && weapon.BurstShotsRemaining <= 0)
                {
                    int burstSize = GetBurstSize(
                        weapon,
                        entity.Index,
                        weapon.ShotSequence
                    );
                    weapon.BurstShotsRemaining = burstSize;
                    weapon.BurstShotsTotal = burstSize;
                }

                float2 targetPosition = PositionLookup[target].Value;
                float minRange = math.clamp(weapon.MinRange, 0f, math.max(0f, weapon.Range));
                float distanceSq = math.distancesq(unitPosition.Value, targetPosition);
                float range = math.max(0f, weapon.Range);

                if (distanceSq < minRange * minRange || distanceSq > range * range)
                {
                    weapons[weaponIndex] = weapon;
                    continue;
                }

                float2 targetVelocity = float2.zero;
                if (MovementLookup.HasComponent(target))
                {
                    UnitMovement targetMovement = MovementLookup[target];
                    targetVelocity = targetMovement.Direction * targetMovement.Speed;
                }

                int spawnedProjectiles = 0;

                for (int pointIndex = 0; pointIndex < firePoints.Length; pointIndex++)
                {
                    UnitWeaponFirePointState firePoint = firePoints[pointIndex];

                    if (firePoint.SlotId != weapon.SlotId)
                        continue;

                    float2 muzzlePosition = weaponPivot +
                        RotateSpriteLocal(firePoint.LocalPosition, weapon.CurrentAngleRadians);

                    float2 direction = CalculateInterceptDirection(
                        muzzlePosition,
                        targetPosition,
                        targetVelocity,
                        weapon.ProjectileSpeed
                    );

                    direction = ApplySpread(
                        direction,
                        weapon.SpreadAngleRadians,
                        entity.Index,
                        weapon.ShotSequence + (uint)pointIndex
                    );

                    CreateProjectile(
                        sortKey,
                        muzzlePosition,
                        direction,
                        target,
                        unitTeam.Value,
                        weapon
                    );

                    spawnedProjectiles++;
                }

                // Если для установки не заданы отдельные точки вылета,
                // используем Pivot установки как временную точку вылета.
                if (spawnedProjectiles == 0)
                {
                    float2 muzzlePosition = weaponPivot;
                    float2 direction = CalculateInterceptDirection(
                        muzzlePosition,
                        targetPosition,
                        targetVelocity,
                        weapon.ProjectileSpeed
                    );

                    direction = ApplySpread(
                        direction,
                        weapon.SpreadAngleRadians,
                        entity.Index,
                        weapon.ShotSequence
                    );

                    CreateProjectile(
                        sortKey,
                        muzzlePosition,
                        direction,
                        target,
                        unitTeam.Value,
                        weapon
                    );

                    spawnedProjectiles = 1;
                }

                if (spawnedProjectiles > 0)
                {
                    weapon.ShotSequence++;

                    if (weapon.UseBurstFire != 0)
                    {
                        weapon.BurstShotsRemaining = math.max(
                            0,
                            weapon.BurstShotsRemaining - 1
                        );

                        if (weapon.BurstShotsRemaining > 0)
                        {
                            weapon.CooldownRemaining = math.max(
                                0.01f,
                                weapon.BurstShotInterval
                            );
                        }
                        else
                        {
                            int completedBurstSize = weapon.BurstShotsTotal;
                            weapon.CooldownRemaining = GetBurstPause(
                                weapon,
                                completedBurstSize,
                                entity.Index,
                                weapon.ShotSequence
                            );
                            weapon.BurstShotsTotal = 0;
                        }
                    }
                    else
                    {
                        weapon.CooldownRemaining = math.max(0.01f, weapon.ReloadTime);
                    }
                }

                weapons[weaponIndex] = weapon;
            }
        }

        private static int GetBurstSize(
            UnitWeaponState weapon,
            int entityIndex,
            uint shotSequence)
        {
            int minimum = math.clamp(weapon.BurstSizeMin, 2, 10);
            int maximum = math.clamp(weapon.BurstSizeMax, minimum, 10);
            if (minimum == maximum)
                return minimum;

            float randomValue = GetDeterministicRandom(
                entityIndex,
                weapon.SlotId,
                shotSequence,
                0xA511E9B3u
            );
            randomValue = math.min(randomValue, 0.99999994f);

            return minimum + (int)math.floor(randomValue * (maximum - minimum + 1));
        }

        private static float GetBurstPause(
            UnitWeaponState weapon,
            int completedBurstSize,
            int entityIndex,
            uint shotSequence)
        {
            float minimum = math.max(0f, weapon.BurstPauseMin);
            float maximum = math.max(minimum, weapon.BurstPauseMax);

            // Короткие очереди получают паузу в нижней части заданного диапазона.
            if (completedBurstSize <= 3)
            {
                float factor = math.clamp(weapon.ShortBurstPauseMaxFactor, 0f, 1f);
                maximum = minimum + (maximum - minimum) * factor;
            }

            float randomValue = GetDeterministicRandom(
                entityIndex,
                weapon.SlotId,
                shotSequence,
                0x63D83595u
            );

            return math.lerp(minimum, maximum, randomValue);
        }

        private static float GetDeterministicRandom(
            int entityIndex,
            int slotId,
            uint sequence,
            uint salt)
        {
            unchecked
            {
                uint value = (uint)entityIndex;
                value ^= (uint)slotId * 0x9E3779B9u;
                value ^= sequence * 0x85EBCA6Bu;
                value ^= salt;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;

                return (value & 0x00FFFFFFu) / 16777215f;
            }
        }

        private bool IsValidEnemy(Entity target, int ownTeam)
        {
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !TeamLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                return false;
            }

            return TeamLookup[target].Value != ownTeam &&
                   HealthLookup[target].Current > 0f;
        }

        private void CreateProjectile(
            int sortKey,
            float2 position,
            float2 direction,
            Entity target,
            int team,
            UnitWeaponState weapon)
        {
            Entity projectile = CommandBuffer.CreateEntity(sortKey);

            CommandBuffer.AddComponent(sortKey, projectile, new ProjectileTag());

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectilePosition { Value = position }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileDirection { Value = direction }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileTarget { Value = target }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileFlightState
                {
                    ElapsedTime = 0f,
                    TraveledDistance = 0f,
                    Height = 0f,
                    VerticalVelocity = CalculateInitialVerticalVelocity(
                        position,
                        target,
                        weapon
                    ),
                    HasImpacted = 0,
                    FuseRemaining = 0f
                }
            );

            CommandBuffer.AddComponent(
                sortKey,
                projectile,
                new ProjectileStats
                {
                    Damage = weapon.Damage,
                    Speed = weapon.ProjectileSpeed,
                    Team = team,
                    Type = weapon.ProjectileType,
                    MaxLifetime = weapon.MaxLifetime,
                    MaxTravelDistance = weapon.MaxTravelDistance,
                    SpreadAngleDegrees = math.degrees(weapon.SpreadAngleRadians),
                    ExplosionRadius = weapon.ExplosionRadius,
                    FuseDelay = weapon.FuseDelay,
                    GravityScale = weapon.GravityScale
                }
            );
        }

        private float CalculateInitialVerticalVelocity(
            float2 muzzlePosition,
            Entity target,
            UnitWeaponState weapon)
        {
            float gravity = 9.81f * math.max(0f, weapon.GravityScale);
            float speed = math.max(0f, weapon.ProjectileSpeed);

            if (gravity <= EPSILON || speed <= EPSILON ||
                !PositionLookup.HasComponent(target))
            {
                return 0f;
            }

            // Подбираем начальную вертикальную скорость так, чтобы снаряд
            // вернулся на уровень земли примерно к моменту достижения цели.
            float distance = math.distance(
                muzzlePosition,
                PositionLookup[target].Value
            );
            float flightTime = distance / speed;

            return 0.5f * gravity * flightTime;
        }

        private static float2 CalculateInterceptDirection(
            float2 muzzlePosition,
            float2 targetPosition,
            float2 targetVelocity,
            float projectileSpeed)
        {
            float2 relativePosition = targetPosition - muzzlePosition;
            float speed = math.max(0f, projectileSpeed);

            if (speed <= EPSILON)
                return math.normalizesafe(relativePosition);

            float a = math.dot(targetVelocity, targetVelocity) - speed * speed;
            float b = 2f * math.dot(relativePosition, targetVelocity);
            float c = math.dot(relativePosition, relativePosition);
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
                    float root = math.sqrt(discriminant);
                    float t1 = (-b - root) / (2f * a);
                    float t2 = (-b + root) / (2f * a);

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

            return math.normalizesafe(
                relativePosition + targetVelocity * interceptTime
            );
        }

        private static float2 ApplySpread(
            float2 direction,
            float spreadAngleRadians,
            int entityIndex,
            uint shotNumber)
        {
            direction = math.normalizesafe(direction);

            if (spreadAngleRadians <= 0f || math.lengthsq(direction) < EPSILON)
                return direction;

            uint seed = (uint)entityIndex + shotNumber * 0x9E3779B9u;
            seed ^= seed >> 16;
            seed *= 0x7FEB352Du;
            seed ^= seed >> 15;
            seed *= 0x846CA68Bu;
            seed ^= seed >> 16;

            float randomValue = (seed & 0x00FFFFFFu) / 16777215f;
            float angle = (randomValue * 2f - 1f) * spreadAngleRadians;

            math.sincos(angle, out float sin, out float cos);

            return new float2(
                direction.x * cos - direction.y * sin,
                direction.x * sin + direction.y * cos
            );
        }

        private static float2 RotateSpriteLocal(float2 value, float worldAngle)
        {
            // Локальная ось +Y спрайта считается направлением вперёд.
            float angle = worldAngle - math.PI * 0.5f;
            math.sincos(angle, out float sin, out float cos);

            return new float2(
                value.x * cos - value.y * sin,
                value.x * sin + value.y * cos
            );
        }
    }
}