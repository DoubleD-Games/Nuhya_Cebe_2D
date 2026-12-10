using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Рассчитывает тактическую точку сближения атакующей формации с общей целью.
    /// </summary>
    [BurstCompile]
    public partial struct UnitFormationCombatMovementJob : IJobEntity
    {
        private const float MINIMUM_STANDOFF_DISTANCE = 0.5f;
        private const float STANDOFF_MARGIN = 0.25f;
        private const float ARRIVAL_DISTANCE = 0.5f;
        private const float DIRECTION_EPSILON_SQ = 0.0001f;

        [ReadOnly]
        public BufferLookup<UnitFormationMemberElement> MembersLookup;

        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        [ReadOnly]
        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        [ReadOnly]
        public ComponentLookup<UnitWeaponStats> WeaponStatsLookup;

        public void Execute(
            Entity groupEntity,
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState)
        {
            if (combatState.HasTarget == 0 ||
                combatState.Target == Entity.Null ||
                !PositionLookup.HasComponent(combatState.Target) ||
                !HealthLookup.HasComponent(combatState.Target) ||
                HealthLookup[combatState.Target].Current <= 0f ||
                !MembersLookup.HasBuffer(groupEntity))
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            DynamicBuffer<UnitFormationMemberElement> members =
                MembersLookup[groupEntity];

            if (members.Length == 0)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            float minimumWeaponRange = float.MaxValue;
            int rangedMemberCount = 0;
            bool allMembersAttack = true;

            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity) ||
                    HealthLookup[memberEntity].Current <= 0f)
                {
                    continue;
                }

                if (PlayerOrderLookup[memberEntity].OrderType !=
                    UnitPlayerOrderType.Attack)
                {
                    allMembersAttack = false;
                    break;
                }

                if (!WeaponStatsLookup.HasComponent(memberEntity))
                    continue;

                float weaponRange = math.max(
                    0f,
                    WeaponStatsLookup[memberEntity].Range
                );

                minimumWeaponRange = math.min(
                    minimumWeaponRange,
                    weaponRange
                );

                rangedMemberCount++;
            }

            if (!allMembersAttack || rangedMemberCount == 0)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            float2 targetPosition =
                PositionLookup[combatState.Target].Value;

            float2 toTarget = targetPosition - group.CurrentPosition;
            float distanceSq = math.lengthsq(toTarget);

            float2 forward = math.normalizesafe(
                toTarget,
                group.Forward
            );

            if (math.lengthsq(forward) <= DIRECTION_EPSILON_SQ)
                forward = new float2(0f, 1f);

            group.Forward = forward;

            UnitFormationSlotUtility.CalculateDimensions(
                members.Length,
                group.FormationType,
                out int columns,
                out int rows
            );

            float rearwardExtent = 0f;
            float forwardExtent = 0f;
            float halfFormationDepth =
                math.max(0, rows - 1) * 0.5f *
                math.max(0f, group.Spacing);

            switch (group.FormationType)
            {
                case UnitFormationType.Column:
                    // Первый ряд колонны находится в центре, остальные позади.
                    rearwardExtent = math.max(0, rows - 1) *
                        math.max(0f, group.Spacing);
                    break;

                case UnitFormationType.Rectangle:
                    forwardExtent = halfFormationDepth;
                    rearwardExtent = halfFormationDepth;
                    break;
            }

            // Не допускаем, чтобы передний ряд пересекал позицию цели.
            // Короткая дальность оружия учитывается по заднему ряду.
            // Если глубина построения больше эффективной дальности,
            // группа сохраняет безопасную дистанцию передним рядом.
            float desiredCenterDistance = math.max(
                forwardExtent + MINIMUM_STANDOFF_DISTANCE,
                minimumWeaponRange - rearwardExtent - STANDOFF_MARGIN
            );

            float2 tacticalDestination =
                targetPosition - forward * desiredCenterDistance;

            combatState.TacticalDestination = tacticalDestination;
            combatState.HasTacticalDestination = 1;

            float tacticalDistanceSq = math.distancesq(
                group.CurrentPosition,
                tacticalDestination
            );

            group.IsMoving = tacticalDistanceSq >
                ARRIVAL_DISTANCE * ARRIVAL_DISTANCE
                ? (byte)1
                : (byte)0;
        }

        private static void ReturnToPlayerDestination(
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState)
        {
            combatState.TacticalDestination = float2.zero;
            combatState.HasTacticalDestination = 0;

            float distanceSq = math.distancesq(
                group.CurrentPosition,
                group.Destination
            );

            group.IsMoving = distanceSq >
                ARRIVAL_DISTANCE * ARRIVAL_DISTANCE
                ? (byte)1
                : (byte)0;
        }
    }
}
