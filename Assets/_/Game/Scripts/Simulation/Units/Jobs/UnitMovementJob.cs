using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет положение юнитов с учётом их модели движения.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementJob : IJobEntity
    {
        private const float SPEED_EPSILON = 0.0001f;
        private const float ANGULAR_EPSILON = 0.0001f;

        public float DeltaTime;

        public void Execute(
            ref UnitPosition position,
            in UnitMovementConfiguration configuration,
            ref UnitMovementState movementState,
            ref UnitMovement movement)
        {
            float deltaTime = math.max(0f, DeltaTime);

            if (configuration.Type == UnitMovementType.Wheeled)
            {
                UpdateWheeledMovement(
                    ref position,
                    ref movementState,
                    ref movement,
                    deltaTime
                );

                return;
            }

            // Гусеничная техника и пехота сохраняют прежнюю модель перемещения.
            position.Value += movement.Direction * movement.Speed * deltaTime;
        }

        private static void UpdateWheeledMovement(
            ref UnitPosition position,
            ref UnitMovementState movementState,
            ref UnitMovement movement,
            float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            float signedSpeed = movementState.CurrentSpeed;
            float angularVelocity = movementState.AngularVelocity;

            float2 heading = math.normalizesafe(
                movementState.Heading,
                new float2(1f, 0f)
            );

            if (math.abs(signedSpeed) > SPEED_EPSILON)
            {
                // Используем средний курс за шаг, чтобы позиция и поворот
                // соответствовали одной кинематической траектории.
                float angleStep = angularVelocity * deltaTime;
                float halfAngle = angleStep * 0.5f;

                float sine = math.sin(halfAngle);
                float cosine = math.cos(halfAngle);

                float2 middleHeading = new float2(
                    heading.x * cosine - heading.y * sine,
                    heading.x * sine + heading.y * cosine
                );

                position.Value += middleHeading * signedSpeed * deltaTime;

                float fullSine = math.sin(angleStep);
                float fullCosine = math.cos(angleStep);

                heading = math.normalizesafe(
                    new float2(
                        heading.x * fullCosine - heading.y * fullSine,
                        heading.x * fullSine + heading.y * fullCosine
                    ),
                    heading
                );

                movementState.Heading = heading;
            }
            else
            {
                // Колёсная машина не может поворачивать корпус на месте.
                movementState.AngularVelocity = 0f;
            }

            movement.Direction = signedSpeed > 0f
                ? heading
                : signedSpeed < 0f
                    ? -heading
                    : float2.zero;

            movement.Speed = math.abs(signedSpeed);
        }
    }
}