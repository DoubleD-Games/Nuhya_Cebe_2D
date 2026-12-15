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
        private const float WHEELED_REVERSE_DOT_THRESHOLD = -0.5f;
        private const float WHEELED_MINIMUM_TURN_SPEED_FACTOR = 0.25f;
        private const float WHEELED_STEERING_GAIN = 2f;
        private const float WHEEL_BASE_EPSILON = 0.001f;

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
                        if (intent.HasPlannedMovement != 0)
                        {
                            int plannedGear =
                                intent.PlannedGear < 0 ? -1 : 1;

                            float plannedSpeed = math.max(
                                0f,
                                intent.PlannedSpeed
                            );

                            targetSpeed = plannedGear > 0
                                ? math.min(
                                    plannedSpeed,
                                    math.max(0f, configuration.MaxForwardSpeed)
                                )
                                : -math.min(
                                    plannedSpeed,
                                    math.max(0f, configuration.MaxReverseSpeed)
                                );
                        }
                        else
                        {
                            float headingAlignment =
                                math.dot(heading, desiredDirection);

                            // Резервное управление используется, если маршрут не построен.
                            bool moveInReverse =
                                headingAlignment < WHEELED_REVERSE_DOT_THRESHOLD;

                            if (moveInReverse)
                                desiredHeading = -desiredDirection;

                            float headingError = math.abs(math.atan2(
                                heading.x * desiredHeading.y -
                                heading.y * desiredHeading.x,
                                math.dot(heading, desiredHeading)
                            ));

                            float turnSpeedFactor = math.lerp(
                                1f,
                                WHEELED_MINIMUM_TURN_SPEED_FACTOR,
                                math.saturate(headingError / math.PI)
                            );

                            targetSpeed = moveInReverse
                                ? -math.max(0f, configuration.MaxReverseSpeed) *
                                  turnSpeedFactor
                                : math.max(0f, configuration.MaxForwardSpeed) *
                                  turnSpeedFactor;
                        }

                        break;
                    }

                    case UnitMovementType.Tracked:
                    {
                        float headingAlignment =
                            math.clamp(math.dot(heading, desiredDirection), -1f, 1f);

                        float forwardTurnAngle = math.acos(headingAlignment);
                        float reverseTurnAngle =
                            math.abs(math.PI - forwardTurnAngle);

                        float forwardSpeed =
                            math.max(0.01f, configuration.MaxForwardSpeed);
                        float reverseSpeed =
                            math.max(0.01f, configuration.MaxReverseSpeed);
                        float turnRate =
                            math.max(0.01f, configuration.MaxTurnRate);

                        // Сравниваем полное расчётное время: разворот на месте
                        // и движение вперёд против небольшого доворота и заднего хода.
                        // Дистанция задаётся приказом; при её отсутствии сохраняется
                        // прежняя угловая эвристика для боевого и прочего управления.
                        bool moveInReverse;

                        if (intent.DesiredDistance > 0f)
                        {
                            float forwardTime =
                                forwardTurnAngle / turnRate +
                                intent.DesiredDistance / forwardSpeed;

                            float reverseTime =
                                reverseTurnAngle / turnRate +
                                intent.DesiredDistance / reverseSpeed;

                            moveInReverse = reverseTime < forwardTime;
                        }
                        else
                        {
                            moveInReverse = headingAlignment < -0.5f;
                        }

                        if (moveInReverse && configuration.MaxReverseSpeed > 0f)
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

            float turningRadius = math.max(
                configuration.MinTurnRadius,
                MINIMUM_TURN_RADIUS
            );

            if (mustFollowTurningRadius)
            {
                float speedLimitedTurnRate =
                    math.abs(currentSpeed) / turningRadius;

                turnRateLimit = math.min(
                    turnRateLimit,
                    speedLimitedTurnRate
                );
            }

            if (configuration.Type == UnitMovementType.Wheeled)
            {
                if (intent.HasPlannedMovement != 0)
                {
                    // Во время торможения перед сменой передачи сохраняем
                    // руление предыдущего участка, не меняя траекторию резко.
                    if (!changingTravelDirection)
                    {
                        movementState.SteeringAngle = math.clamp(
                            intent.PlannedSteeringAngle,
                            -math.abs(configuration.MaxSteeringAngle),
                            math.abs(configuration.MaxSteeringAngle)
                        );
                    }
                }
                else
                {
                    float steeringAngle = 0f;

                    if (!changingTravelDirection &&
                        math.abs(currentSpeed) > SPEED_EPSILON)
                    {
                        float signedAngle = math.atan2(
                            heading.x * desiredHeading.y -
                            heading.y * desiredHeading.x,
                            math.dot(heading, desiredHeading)
                        );

                        float proportionalTurnRate =
                            math.abs(signedAngle) * WHEELED_STEERING_GAIN;

                        float desiredAngularVelocity =
                            math.sign(signedAngle) *
                            math.min(turnRateLimit, proportionalTurnRate);

                        float wheelBase = math.max(
                            WHEEL_BASE_EPSILON,
                            configuration.WheelBase
                        );

                        // При заднем ходе знак руления меняется:
                        // корпус должен поворачивать в сторону требуемого курса.
                        steeringAngle = math.atan(
                            wheelBase * desiredAngularVelocity / currentSpeed
                        );

                        steeringAngle = math.clamp(
                            steeringAngle,
                            -math.abs(configuration.MaxSteeringAngle),
                            math.abs(configuration.MaxSteeringAngle)
                        );
                    }

                    movementState.SteeringAngle = steeringAngle;
                }
            }
            else
            {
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

                movementState.SteeringAngle = 0f;
                movementState.AngularVelocity = deltaTime > 0f
                    ? angleStep / deltaTime
                    : 0f;
            }

            bool reducingSpeed =
                math.abs(targetSpeed) < math.abs(currentSpeed);

            float speedChangeRate =
                changingTravelDirection || reducingSpeed
                    ? math.max(0f, configuration.Braking)
                    : math.max(0f, configuration.Acceleration);

            if (configuration.Type == UnitMovementType.Wheeled &&
                changingTravelDirection)
            {
                // Перед сменой передачи машина полностью останавливается.
                currentSpeed = MoveTowards(
                    currentSpeed,
                    0f,
                    math.max(0f, configuration.Braking) * deltaTime
                );
            }
            else
            {
                currentSpeed = MoveTowards(
                    currentSpeed,
                    targetSpeed,
                    speedChangeRate * deltaTime
                );
            }

            if (math.abs(currentSpeed) <= SPEED_EPSILON)
                currentSpeed = 0f;

            movementState.Heading = heading;
            movementState.CurrentSpeed = currentSpeed;

            // Совместимый контракт для систем формаций и остальных моделей.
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
