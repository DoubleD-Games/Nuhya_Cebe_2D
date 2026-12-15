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
            in UnitCurrentTarget currentTarget,
            in UnitTurretConfiguration configuration,
            ref UnitTurretState turretState)
        {
            Entity target = currentTarget.Value;

            if (target == Entity.Null ||
                configuration.MaxTurnSpeed <= 0f ||
                !PositionLookup.HasComponent(target))
            {
                return;
            }

            float2 direction =
                PositionLookup[target].Value - unitPosition.Value;

            if (math.lengthsq(direction) <= 0.000001f)
                return;

            direction = math.normalizesafe(direction);

            float2 currentHeading =
                math.normalizesafe(turretState.Heading, new float2(1f, 0f));

            // Вычисляем кратчайший знаковый угол между текущим направлением и целью.
            float cross =
                currentHeading.x * direction.y -
                currentHeading.y * direction.x;

            float dot = math.dot(currentHeading, direction);
            float angleToTarget = math.atan2(cross, dot);

            float maximumStep =
                math.max(0f, configuration.MaxTurnSpeed) *
                math.max(0f, DeltaTime);

            float rotationStep = math.clamp(
                angleToTarget,
                -maximumStep,
                maximumStep
            );

            math.sincos(rotationStep, out float sin, out float cos);

            float2 rotatedHeading = new float2(
                currentHeading.x * cos - currentHeading.y * sin,
                currentHeading.x * sin + currentHeading.y * cos
            );

            turretState.Heading =
                math.normalizesafe(rotatedHeading, currentHeading);
        }
    }
}
