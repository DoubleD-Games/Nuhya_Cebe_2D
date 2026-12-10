
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitTargetSelectionJob : IJobEntity
    {
        [ReadOnly]
        public BufferLookup<UnitDetectedTarget> DetectedTargetsLookup;

        [ReadOnly]
        public ComponentLookup<UnitPosition> UnitPositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> UnitTeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> UnitHealthLookup;

        public void Execute(
            Entity entity,
            in UnitPosition unitPosition,
            in UnitTeam unitTeam,
            ref UnitCurrentTarget currentTarget,
            ref UnitAttackTargetOrder attackTargetOrder)
        {
            // Сначала проверяем ручную цель игрока.
            if (attackTargetOrder.HasTarget != 0)
            {
                Entity manualTarget = attackTargetOrder.Target;

                bool validTarget =
                    manualTarget != Entity.Null &&
                    UnitPositionLookup.HasComponent(manualTarget) &&
                    UnitTeamLookup.HasComponent(manualTarget) &&
                    UnitHealthLookup.HasComponent(manualTarget);

                if (validTarget)
                {
                    UnitTeam targetTeam =
                        UnitTeamLookup[manualTarget];

                    UnitHealth targetHealth =
                        UnitHealthLookup[manualTarget];

                    validTarget =
                        targetTeam.Value != unitTeam.Value &&
                        targetHealth.Current > 0f;
                }

                if (validTarget)
                {
                    currentTarget.Value = manualTarget;
                    return;
                }

                // Если цель больше недействительна,
                // возвращаемся к автоматическому выбору.
                attackTargetOrder.Target = Entity.Null;
                attackTargetOrder.HasTarget = 0;
            }

            Entity bestTarget = Entity.Null;
            float bestDistanceSq = float.MaxValue;

            if (!DetectedTargetsLookup.HasBuffer(entity))
            {
                currentTarget.Value = Entity.Null;
                return;
            }

            DynamicBuffer<UnitDetectedTarget> detectedTargets =
                DetectedTargetsLookup[entity];

            for (int i = 0; i < detectedTargets.Length; i++)
            {
                Entity target = detectedTargets[i].Value;

                if (target == Entity.Null)
                    continue;

                if (!UnitPositionLookup.HasComponent(target) ||
                    !UnitTeamLookup.HasComponent(target) ||
                    !UnitHealthLookup.HasComponent(target))
                {
                    continue;
                }

                if (UnitTeamLookup[target].Value == unitTeam.Value)
                    continue;

                if (UnitHealthLookup[target].Current <= 0f)
                    continue;

                float distanceSq = math.distancesq(
                    unitPosition.Value,
                    UnitPositionLookup[target].Value
                );

                if (distanceSq < bestDistanceSq)
                {
                    bestDistanceSq = distanceSq;
                    bestTarget = target;
                }
            }

            currentTarget.Value = bestTarget;
        }
    }
}
