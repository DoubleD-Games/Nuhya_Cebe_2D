using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Рассчитывает тактическую точку сближения или поиска по последней известной позиции.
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
            if (!MembersLookup.HasBuffer(groupEntity))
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

            bool hasLiveContact =
                combatState.HasTarget != 0 &&
                combatState.Target != Entity.Null &&
                PositionLookup.HasComponent(combatState.Target) &&
                HealthLookup.HasComponent(combatState.Target) &&
                HealthLookup[combatState.Target].Current > 0f;

            bool hasLastKnownPosition =
                combatState.HasLastKnownPosition != 0;

            if (!hasLiveContact && !hasLastKnownPosition)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            // При потере контакта используем только сохранённые координаты.
            // Текущая позиция невидимого противника здесь не читается.
            float2 referencePosition = hasLiveContact
                ? PositionLookup[combatState.Target].Value
                : combatState.LastKnownPosition;

            float minimumWeaponRange = float.MaxValue;
            int rangedMemberCount = 0;
            int activeMemberCount = 0;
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

                activeMemberCount++;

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

            if (!allMembersAttack ||
                activeMemberCount == 0 ||
                rangedMemberCount == 0)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            float2 toReference =
                referencePosition - group.CurrentPosition;

            float2 forward = math.normalizesafe(
                toReference,
                group.Forward
            );

            if (math.lengthsq(forward) <= DIRECTION_EPSILON_SQ)
                forward = new float2(0f, 1f);

            group.Forward = forward;

            UnitFormationSlotUtility.CalculateDimensions(
                members.Length,
                group.FormationType,
                out _,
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

            // Сохраняем безопасную дистанцию переднего ряда и учитываем дальность
            // оружия заднего ряда, насколько это позволяет геометрия построения.
            float desiredCenterDistance = math.max(
                forwardExtent + MINIMUM_STANDOFF_DISTANCE,
                minimumWeaponRange - rearwardExtent - STANDOFF_MARGIN
            );

            combatState.TacticalDestination =
                referencePosition - forward * desiredCenterDistance;

            combatState.HasTacticalDestination = 1;

            float tacticalDistanceSq = math.distancesq(
                group.CurrentPosition,
                combatState.TacticalDestination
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
