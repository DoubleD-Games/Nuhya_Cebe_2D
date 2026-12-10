using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выбирает единую боевую цель для всех участников атакующей формации.
    /// </summary>
    [BurstCompile]
    public partial struct UnitFormationCombatTargetSelectionJob : IJobEntity
    {
        [ReadOnly]
        public BufferLookup<UnitDetectedTarget> DetectedTargetsLookup;

        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> TeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        [ReadOnly]
        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        public ComponentLookup<UnitCurrentTarget> CurrentTargetLookup;

        public void Execute(
            Entity groupEntity,
            in UnitFormationGroup group,
            in DynamicBuffer<UnitFormationMemberElement> members,
            ref UnitFormationCombatState combatState)
        {
            int groupTeam = -1;
            bool canAcquireTarget = true;
            int activeMemberCount = 0;

            // Общая цель включается только для группы с приказом Attack.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !TeamLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity))
                {
                    continue;
                }

                if (HealthLookup[memberEntity].Current <= 0f)
                    continue;

                UnitPlayerOrder order = PlayerOrderLookup[memberEntity];
                int memberTeam = TeamLookup[memberEntity].Value;

                if (groupTeam < 0)
                    groupTeam = memberTeam;
                else if (groupTeam != memberTeam)
                    canAcquireTarget = false;

                if (order.OrderType != UnitPlayerOrderType.Attack)
                    canAcquireTarget = false;

                activeMemberCount++;
            }

            if (!canAcquireTarget || activeMemberCount == 0)
            {
                ClearGroupTarget(members, ref combatState);
                return;
            }

            Entity bestTarget = Entity.Null;
            float2 bestTargetPosition = combatState.LastKnownPosition;
            float bestDistanceSq = float.MaxValue;

            // Сохраняем прежнюю цель, пока она существует и остаётся вражеской.
            if (combatState.HasTarget != 0 &&
                IsValidEnemy(combatState.Target, groupTeam))
            {
                bestTarget = combatState.Target;
                bestTargetPosition = PositionLookup[bestTarget].Value;
                bestDistanceSq = math.distancesq(
                    group.CurrentPosition,
                    bestTargetPosition
                );
            }

            // Собираем кандидатов из буферов обнаружения всех участников.
            for (int memberIndex = 0;
                 memberIndex < members.Length;
                 memberIndex++)
            {
                Entity memberEntity = members[memberIndex].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !TeamLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity) ||
                    HealthLookup[memberEntity].Current <= 0f ||
                    TeamLookup[memberEntity].Value != groupTeam)
                {
                    continue;
                }

                if (!DetectedTargetsLookup.HasBuffer(memberEntity))
                    continue;

                DynamicBuffer<UnitDetectedTarget> detectedTargets =
                    DetectedTargetsLookup[memberEntity];

                for (int targetIndex = 0;
                     targetIndex < detectedTargets.Length;
                     targetIndex++)
                {
                    Entity candidate = detectedTargets[targetIndex].Value;

                    if (!IsValidEnemy(candidate, groupTeam))
                        continue;

                    float2 candidatePosition = PositionLookup[candidate].Value;
                    float distanceSq = math.distancesq(
                        group.CurrentPosition,
                        candidatePosition
                    );

                    bool isCloser = distanceSq < bestDistanceSq;
                    bool winsTie = distanceSq == bestDistanceSq &&
                        IsEntityBefore(candidate, bestTarget);

                    if (!isCloser && !winsTie)
                        continue;

                    bestDistanceSq = distanceSq;
                    bestTarget = candidate;
                    bestTargetPosition = candidatePosition;
                }
            }

            combatState.Target = bestTarget;
            combatState.LastKnownPosition = bestTargetPosition;
            combatState.HasTarget =
                bestTarget == Entity.Null ? (byte)0 : (byte)1;

            // Все живые участники атакующей группы получают одну цель.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!CurrentTargetLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity) ||
                    HealthLookup[memberEntity].Current <= 0f)
                {
                    continue;
                }

                UnitCurrentTarget currentTarget =
                    CurrentTargetLookup[memberEntity];

                currentTarget.Value = bestTarget;
                CurrentTargetLookup[memberEntity] = currentTarget;
            }
        }

        private bool IsValidEnemy(Entity target, int groupTeam)
        {
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !TeamLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                return false;
            }

            return TeamLookup[target].Value != groupTeam &&
                   HealthLookup[target].Current > 0f;
        }

        private static bool IsEntityBefore(Entity candidate, Entity current)
        {
            if (current == Entity.Null)
                return true;

            if (candidate.Index != current.Index)
                return candidate.Index < current.Index;

            return candidate.Version < current.Version;
        }

        private void ClearGroupTarget(
            DynamicBuffer<UnitFormationMemberElement> members,
            ref UnitFormationCombatState combatState)
        {
            combatState.Target = Entity.Null;
            combatState.LastKnownPosition = float2.zero;
            combatState.HasTarget = 0;

            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!CurrentTargetLookup.HasComponent(memberEntity))
                    continue;

                UnitCurrentTarget currentTarget =
                    CurrentTargetLookup[memberEntity];

                currentTarget.Value = Entity.Null;
                CurrentTargetLookup[memberEntity] = currentTarget;
            }
        }
    }
