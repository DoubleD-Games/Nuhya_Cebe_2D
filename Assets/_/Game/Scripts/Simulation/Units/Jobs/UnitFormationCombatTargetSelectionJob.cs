using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выбирает общую цель формации только среди целей, обнаруженных её участниками.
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

        [NativeDisableParallelForRestriction]
        public ComponentLookup<UnitCurrentTarget> CurrentTargetLookup;

        public void Execute(
            Entity groupEntity,
            in UnitFormationGroup group,
            DynamicBuffer<UnitFormationMemberElement> members,
            ref UnitFormationCombatState combatState)
        {
            int groupTeam = 0;
            bool hasGroupTeam = false;
            bool canAcquireTarget = true;
            int activeMemberCount = 0;

            // Общая цель используется только однородной атакующей группой.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !TeamLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity) ||
                    HealthLookup[memberEntity].Current <= 0f)
                {
                    continue;
                }

                int memberTeam = TeamLookup[memberEntity].Value;

                if (!hasGroupTeam)
                {
                    groupTeam = memberTeam;
                    hasGroupTeam = true;
                }
                else if (groupTeam != memberTeam)
                {
                    canAcquireTarget = false;
                }

                if (PlayerOrderLookup[memberEntity].OrderType !=
                    UnitPlayerOrderType.Attack)
                {
                    canAcquireTarget = false;
                }

                activeMemberCount++;
            }

            if (!canAcquireTarget || activeMemberCount == 0)
            {
                ResetGroupTarget(ref combatState);
                return;
            }

            bool clearLastKnownPosition = false;

            // Сохраняем ссылку на последнюю цель даже после потери контакта,
            // чтобы распознать её уничтожение или удаление из ECS World.
            if (combatState.HasLastKnownPosition != 0 &&
                combatState.LastKnownTarget != Entity.Null)
            {
                Entity rememberedTarget = combatState.LastKnownTarget;

                if (!PositionLookup.HasComponent(rememberedTarget) ||
                    !TeamLookup.HasComponent(rememberedTarget) ||
                    !HealthLookup.HasComponent(rememberedTarget))
                {
                    clearLastKnownPosition = true;
                }
                else if (HealthLookup[rememberedTarget].Current <= 0f ||
                         TeamLookup[rememberedTarget].Value == groupTeam)
                {
                    clearLastKnownPosition = true;
                }
            }

            Entity bestTarget = Entity.Null;
            float2 bestTargetPosition = combatState.LastKnownPosition;
            float bestDistanceSq = float.MaxValue;

            // Ищем только среди целей, которые сейчас видит хотя бы один участник.
            for (int memberIndex = 0;
                 memberIndex < members.Length;
                 memberIndex++)
            {
                Entity memberEntity = members[memberIndex].Value;

                if (!IsAliveFriendlyMember(memberEntity, groupTeam))
                    continue;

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

            if (bestTarget != Entity.Null)
            {
                // Контакт подтверждён: обновляем цель и её последнюю известную позицию.
                combatState.Target = bestTarget;
                combatState.LastKnownTarget = bestTarget;
                combatState.LastKnownPosition = bestTargetPosition;
                combatState.HasTarget = 1;
                combatState.HasLastKnownPosition = 1;
                combatState.SearchElapsed = 0f;
                combatState.SearchRadius = 0f;
                combatState.SearchWaypointIndex = 0;
                combatState.SearchDestination = float2.zero;
                combatState.IsSearching = 0;
                combatState.HasSearchDestination = 0;
            }
            else
            {
                // Контакт потерян: цель больше не доступна для стрельбы,
                // но координаты последнего обнаружения сохраняются.
                combatState.Target = Entity.Null;
                combatState.HasTarget = 0;

                if (clearLastKnownPosition)
                {
                    combatState.LastKnownTarget = Entity.Null;
                    combatState.LastKnownPosition = float2.zero;
                    combatState.HasLastKnownPosition = 0;
                    combatState.SearchElapsed = 0f;
                    combatState.SearchRadius = 0f;
                    combatState.SearchWaypointIndex = 0;
                    combatState.SearchDestination = float2.zero;
                    combatState.IsSearching = 0;
                    combatState.HasSearchDestination = 0;
                }
            }

            // Записываем цель всем живым участникам. При потере контакта
            // Entity.Null немедленно прекращает стрельбу по невидимому врагу.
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

        private bool IsAliveFriendlyMember(
            Entity memberEntity,
            int groupTeam)
        {
            return PlayerOrderLookup.HasComponent(memberEntity) &&
                   TeamLookup.HasComponent(memberEntity) &&
                   HealthLookup.HasComponent(memberEntity) &&
                   HealthLookup[memberEntity].Current > 0f &&
                   TeamLookup[memberEntity].Value == groupTeam;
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

        private static void ResetGroupTarget(
            ref UnitFormationCombatState combatState)
        {
            // Для Move и других приказов индивидуальные цели участников не меняем.
            combatState.Target = Entity.Null;
            combatState.LastKnownTarget = Entity.Null;
            combatState.LastKnownPosition = float2.zero;
            combatState.TacticalDestination = float2.zero;
            combatState.SearchDestination = float2.zero;
            combatState.SearchElapsed = 0f;
            combatState.SearchRadius = 0f;
            combatState.SearchWaypointIndex = 0;
            combatState.HasTarget = 0;
            combatState.HasLastKnownPosition = 0;
            combatState.HasTacticalDestination = 0;
            combatState.IsSearching = 0;
            combatState.HasSearchDestination = 0;
        }
    }
}
