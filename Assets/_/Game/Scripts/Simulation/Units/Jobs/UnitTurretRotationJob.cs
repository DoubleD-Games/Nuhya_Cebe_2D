using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitTurretRotationJob : IJobEntity
    {
        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        public float DeltaTime;

        public void Execute(
            in UnitPosition unitPosition,
            in UnitMovementState movementState,
            in UnitCurrentTarget currentTarget,
            in UnitTurretConfiguration configuration,
            ref UnitTurretState turretState)
        {
            float2 bodyHeading = math.normalizesafe(
                movementState.Heading,
                new float2(1f, 0f)
            );

            float2 previousBodyHeading = math.normalizesafe(
                turretState.PreviousBodyHeading,
                bodyHeading
            );

            Entity target = currentTarget.Value;
            bool canAimAtTarget =
                target != Entity.Null &&
                PositionLookup.HasComponent(target) &&
                configuration.MaxTurnSpeed > 0f;

            float2 mountHeading = math.normalizesafe(
                configuration.MountHeading,
                bodyHeading
            );

            float2 turretWorldPosition = unitPosition.Value +
                configuration.VisualCenterOffset +
                RotateLocalOffset(configuration.MountOffset, mountHeading);

            float2 targetDirection = float2.zero;

            if (canAimAtTarget)
            {
                targetDirection =
                    PositionLookup[target].Value - turretWorldPosition;

                canAimAtTarget = math.lengthsq(targetDirection) > 0.000001f;
            }

            float2 currentTurretHeading = math.normalizesafe(
                turretState.Heading,
                bodyHeading
            );

            if (canAimAtTarget)
            {
                targetDirection = math.normalizesafe(targetDirection);

                float cross =
                    currentTurretHeading.x * targetDirection.y -
                    currentTurretHeading.y * targetDirection.x;

                float dot = math.dot(currentTurretHeading, targetDirection);
                float angleToTarget = math.atan2(cross, dot);

                float maximumStep =
                    configuration.MaxTurnSpeed * math.max(0f, DeltaTime);

                float rotationStep = math.clamp(
                    angleToTarget,
                    -maximumStep,
                    maximumStep
                );

                turretState.Heading = RotateDirection(
                    currentTurretHeading,
                    rotationStep
                );
            }
            else
            {
                // Без действующей цели башня сохраняет угол относительно корпуса.
                float bodyRotation = math.atan2(
                    previousBodyHeading.x * bodyHeading.y -
                    previousBodyHeading.y * bodyHeading.x,
                    math.dot(previousBodyHeading, bodyHeading)
                );

                turretState.Heading = RotateDirection(
                    currentTurretHeading,
                    bodyRotation
                );
            }

            turretState.PreviousBodyHeading = bodyHeading;
        }

        private static float2 RotateLocalOffset(float2 localOffset, float2 forward)
        {
            // Локальная ось Y направлена вперёд, локальная X — вправо.
            float2 right = new float2(forward.y, -forward.x);
            return right * localOffset.x + forward * localOffset.y;
        }

        private static float2 RotateDirection(float2 direction, float angle)
        {
            math.sincos(angle, out float sin, out float cos);

            return math.normalizesafe(
                new float2(
                    direction.x * cos - direction.y * sin,
                    direction.x * sin + direction.y * cos
                ),
                direction
            );
        }
    }
}