using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет виртуальный центр группы, её направление и позиции слотов.
    /// </summary>
    [BurstCompile]
    public partial struct UnitFormationMovementJob : IJobEntity
    {
        private const float ARRIVAL_DISTANCE = 0.5f;
        private const float FORMATION_SPEED_FACTOR = 0.75f;
        private const float DIRECTION_EPSILON_SQ = 0.0001f;

        [ReadOnly]
        public BufferLookup<UnitFormationMemberElement> MembersLookup;

        [ReadOnly]
        public ComponentLookup<UnitMovement> MovementLookup;

        [ReadOnly]
        public ComponentLookup<UnitFormationCombatState> CombatStateLookup;

        [ReadOnly]
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        // Запись безопасна при условии, что каждый юнит принадлежит не более чем одной группе.
        [NativeDisableParallelForRestriction]
        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        public float DeltaTime;

        public void Execute(
            Entity groupEntity,
            ref UnitFormationGroup group)
        {
            if (!MembersLookup.HasBuffer(groupEntity))
                return;

            DynamicBuffer<UnitFormationMemberElement> members =
                MembersLookup[groupEntity];

            if (members.Length == 0)
            {
                group.IsMoving = 0;
                return;
            }

            float2 movementDestination = group.Destination;
            bool hasTacticalDestination = false;

            if (group.TacticalMode == UnitFormationTacticalMode.Defend ||
                group.TacticalMode == UnitFormationTacticalMode.HoldPosition)
            {
                movementDestination = group.CurrentPosition;
            }

            if (group.TacticalMode == UnitFormationTacticalMode.Assault &&
                CombatStateLookup.HasComponent(groupEntity))
            {
                UnitFormationCombatState combatState =
                    CombatStateLookup[groupEntity];

                if (combatState.HasTacticalDestination != 0)
                {
                    movementDestination = combatState.TacticalDestination;
                    hasTacticalDestination = true;
                }
            }

            // Даже остановившаяся атакующая группа обновляет позиции слотов,
            // если её фронт повернулся к новой тактической цели.
            bool mustRefreshFacing =
                group.TacticalMode == UnitFormationTacticalMode.Defend ||
                group.TacticalMode == UnitFormationTacticalMode.Withdraw;

            if (group.IsMoving == 0 &&
                !hasTacticalDestination &&
                !mustRefreshFacing)
            {
                return;
            }

            float speedSum = 0f;
            float2 velocitySum = float2.zero;
            int validMemberCount = 0;

            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!MovementLookup.HasComponent(memberEntity) ||
                    !PlayerOrderLookup.HasComponent(memberEntity))
                {
                    continue;
                }

                UnitMovement movement = MovementLookup[memberEntity];
                float speed = math.max(0f, movement.Speed);

                speedSum += speed;
                velocitySum += movement.Direction * speed;
                validMemberCount++;
            }

            if (validMemberCount == 0)
                return;

            float2 toDestination =
                movementDestination - group.CurrentPosition;

            float distanceSq = math.lengthsq(toDestination);

            if (distanceSq > DIRECTION_EPSILON_SQ)
            {
                float2 directionToDestination =
                    math.normalizesafe(toDestination);

                float velocityLengthSq = math.lengthsq(velocitySum);

                // В обычном движении сохраняем ориентацию по движению участников.
                // При боевом сближении направление фронта задаёт тактическая система.
                if (!hasTacticalDestination &&
                    group.TacticalMode == UnitFormationTacticalMode.Assault)
                {
                    if (velocityLengthSq > DIRECTION_EPSILON_SQ)
                    {
                        group.Forward =
                            math.normalizesafe(velocitySum, directionToDestination);
                    }
                    else
                    {
                        group.Forward = directionToDestination;
                    }
                }

                float averageSpeed =
                    speedSum / validMemberCount * FORMATION_SPEED_FACTOR;

                float distance = math.sqrt(distanceSq);
                float stepDistance = math.min(
                    distance,
                    averageSpeed * DeltaTime
                );

                group.CurrentPosition +=
                    directionToDestination * stepDistance;

                if (distance - stepDistance <= ARRIVAL_DISTANCE)
                {
                    group.CurrentPosition = movementDestination;
                    group.IsMoving = 0;
                }
            }
            else
            {
                group.CurrentPosition = movementDestination;
                group.IsMoving = 0;
            }

            // Каждый участник продолжает следовать за своим слотом,
            // пока центр группы движется к приказу или боевой позиции.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !FormationMemberLookup.HasComponent(memberEntity))
                {
                    continue;
                }

                UnitPlayerOrder order =
                    PlayerOrderLookup[memberEntity];

                UnitFormationMember member =
                    FormationMemberLookup[memberEntity];

                order.Destination =
                    UnitFormationSlotUtility.CalculatePosition(
                        group,
                        member.SlotIndex
                    );

                order.HasMoveOrder = 1;
                PlayerOrderLookup[memberEntity] = order;
            }
        }
    }
}
