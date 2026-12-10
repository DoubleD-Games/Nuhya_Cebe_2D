using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Применяет выбранное намерение с плавным изменением направления движения.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementIntentResolveJob : IJobEntity
    {
        private const float TURN_SPEED = 12f;
        private const float DIRECTION_EPSILON_SQ = 0.000001f;

        public float DeltaTime;

        public void Execute(
            in UnitMovementIntent intent,
            ref UnitMovement movement)
        {
            float2 targetDirection = intent.Direction;

            // Остановка по приказу или при отсутствии намерения остаётся мгновенной.
            if (math.lengthsq(targetDirection) <= DIRECTION_EPSILON_SQ)
            {
                movement.Direction = float2.zero;
                return;
            }

            targetDirection = math.normalizesafe(targetDirection);

            // Если юнит стоял, сразу задаём ему новое направление.
            if (math.lengthsq(movement.Direction) <= DIRECTION_EPSILON_SQ)
            {
                movement.Direction = targetDirection;
                return;
            }

            // Экспоненциальное сглаживание не зависит от частоты кадров.
            float blend = 1f - math.exp(
                -TURN_SPEED * math.max(0f, DeltaTime)
            );

            movement.Direction = math.normalizesafe(
                math.lerp(
                    movement.Direction,
                    targetDirection,
                    blend
                ),
                targetDirection
            );
        }
    }
}
