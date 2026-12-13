using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Преобразует намерение движения в физически допустимый курс и скорость юнита.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementIntentResolveJob : IJobEntity
    {
        private const float DIRECTION_EPSILON_SQ = 0.000001f;
        private const float SPEED_EPSILON = 0.0001f;
        private const float MINIMUM_TURN_RADIUS = 0.01f;
        private const float WHEELED_REVERSE_DOT_THRESHOLD = -0.70710678f;
        private const float WHEELED_MINIMUM_TURN_SPEED_FACTOR = 0.35f;

        public float DeltaTime;

        public void Execute(
            in UnitMovementIntent intent,
            in UnitMovementConfiguration configuration,
            ref UnitMovementState movementState,
            ref UnitMovement movement)
        {
            float deltaTime = math.max(0f, DeltaTime);
            float2 heading = math.normalizesafe(
                movementState.Heading,
                new float2(1f, 0f)
            );

            float2 desiredHeading = heading;
            float targetSpeed = 0f;
            bool hasMovementIntent =
                math.lengthsq(intent.Direction) > DIRECTION_EPSILON_SQ;

            if (hasMovementIntent)
            {
                float2 desiredDirection =
                    math.normalizesafe(intent.Direction, heading);

                desiredHeading = desiredDirection;

                switch (configuration.Type)
                {
                    case UnitMovementType.Wheeled:
                    {
                        float headingAlignment =
                            math.dot(heading, desiredDirection);

                        // Задний ход выбирается только для цели в заднем секторе
                        // шириной 90 градусов, а не при любом отклонении за боковую ось.
                        bool moveInReverse =
                            headingAlignment < WHEELED_REVERSE_DOT_THRESHOLD;

                        if (moveInReverse)
                            desiredHeading = -desiredDirection;

                        // При большом угле к требуемому курсу заранее снижаем скорость.
                        // Это не позволяет колёсной машине проходить повороты
                        // на максимальной скорости.
                        float travelAlignment = math.saturate(
                            math.dot(heading, desiredHeading)
                        );

                        float turnSpeedFactor = math.lerp(
                            WHEELED_MINIMUM_TURN_SPEED_FACTOR,
                            1f,
                            travelAlignment
                        );

                        targetSpeed = moveInReverse
                            ? -math.max(0f, configuration.MaxReverseSpeed) *
                              turnSpeedFactor
                            : math.max(0f, configuration.MaxForwardSpeed) *
                              turnSpeedFactor;

                        break;
                    }

                    case UnitMovementType.Tracked:
                    {
                        float headingAlignment =
                            math.dot(heading, desiredDirection);

                        // Если цель находится далеко за кормой, гусеничная машина
                        // предпочитает задний ход длинному развороту.
                        if (headingAlignment < -0.5f &&
                            configuration.MaxReverseSpeed > 0f)
                        {
                            desiredHeading = -desiredDirection;
                            targetSpeed = -configuration.MaxReverseSpeed;
                        }
                        else
                        {
                            targetSpeed = math.max(
                                0f,
                                configuration.MaxForwardSpeed
                            );

                            // При развороте более чем на 90 градусов гусеничная машина
                            // сначала сбрасывает скорость и разворачивается на месте.
                            if (configuration.CanPivotTurn != 0 &&
                                headingAlignment < 0f)
                            {
                                targetSpeed = 0f;
                            }
                        }

                        break;
                    }

                    case UnitMovementType.Infantry:
                    default:
                    {
                        targetSpeed = math.max(
                            0f,
                            configuration.MaxForwardSpeed
                        );
                        break;
                    }
                }
            }

            float currentSpeed = movementState.CurrentSpeed;
            bool changingTravelDirection =
                currentSpeed * targetSpeed < 0f;

            float turnRateLimit = math.max(
                0f,
                configuration.MaxTurnRate
            );

            bool mustFollowTurningRadius =
                configuration.Type == UnitMovementType.Wheeled ||
                configuration.CanPivotTurn == 0;

            if (mustFollowTurningRadius)
            {
                float turningRadius = math.max(
                    configuration.MinTurnRadius,
                    MINIMUM_TURN_RADIUS
                );

                float speedLimitedTurnRate =
                    math.abs(currentSpeed) / turningRadius;

                turnRateLimit = math.min(
                    turnRateLimit,
                    speedLimitedTurnRate
                );
            }

            // При переходе с переднего хода на задний (и обратно) сначала
            // завершаем торможение. Корпус не начинает манёвр до смены передачи.
            float angleStep = 0f;

            if (!changingTravelDirection)
            {
                float signedAngle = math.atan2(
                    heading.x * desiredHeading.y -
                    heading.y * desiredHeading.x,
                    math.dot(heading, desiredHeading)
                );

                float maximumAngleStep = turnRateLimit * deltaTime;
                angleStep = math.clamp(
                    signedAngle,
                    -maximumAngleStep,
                    maximumAngleStep
                );

                // Поворачиваем двумерный вектор напрямую: math.rotate в Unity.Mathematics
                // ожидает AffineTransform и не имеет нужной здесь перегрузки float2.
                float sine = math.sin(angleStep);
                float cosine = math.cos(angleStep);

                heading = math.normalizesafe(
                    new float2(
                        heading.x * cosine - heading.y * sine,
                        heading.x * sine + heading.y * cosine
                    ),
                    heading
                );
            }

            bool reducingSpeed =
                math.abs(targetSpeed) < math.abs(currentSpeed);

            float speedChangeRate =
                changingTravelDirection || reducingSpeed
                    ? math.max(0f, configuration.Braking)
                    : math.max(0f, configuration.Acceleration);

            currentSpeed = MoveTowards(
                currentSpeed,
                targetSpeed,
                speedChangeRate * deltaTime
            );

            if (math.abs(currentSpeed) <= SPEED_EPSILON)
                currentSpeed = 0f;

            movementState.Heading = heading;
            movementState.CurrentSpeed = currentSpeed;
            movementState.AngularVelocity = deltaTime > 0f
                ? angleStep / deltaTime
                : 0f;

            // Совместимый контракт для остальных систем: направление фактического
            // перемещения и неотрицательная величина текущей скорости.
            movement.Direction = currentSpeed > 0f
                ? heading
                : currentSpeed < 0f
                    ? -heading
                    : float2.zero;

            movement.Speed = math.abs(currentSpeed);
        }

        private static float MoveTowards(
            float current,
            float target,
            float maximumDelta)
        {
            float difference = target - current;

            if (math.abs(difference) <= maximumDelta)
                return target;

            return current + math.sign(difference) * maximumDelta;
        }
    }
}