using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Перемещает центр формации к приказу игрока и обновляет позиции её участников.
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
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        // Запись безопасна при условии, что каждый юнит принадлежит не более чем одной группе.
        [NativeDisableParallelForRestriction]
        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        public float DeltaTime;

        public void Execute(Entity groupEntity, ref UnitFormationGroup group)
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

            float2 toDestination = group.Destination - group.CurrentPosition;
            float distanceSq = math.lengthsq(toDestination);

            // Остановленная группа не должна повторно выдавать приказы к тем же слотам.
            if (group.IsMoving == 0 &&
                distanceSq <= ARRIVAL_DISTANCE * ARRIVAL_DISTANCE)
            {
                return;
            }

            if (distanceSq <= ARRIVAL_DISTANCE * ARRIVAL_DISTANCE)
            {
                group.CurrentPosition = group.Destination;
                group.IsMoving = 0;
            }
            else
            {
                float speedSum = 0f;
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
                    validMemberCount++;
                }

                if (validMemberCount == 0)
                    return;

                float2 direction = math.normalizesafe(toDestination);
                group.Forward = direction;

                float averageSpeed =
                    speedSum / validMemberCount * FORMATION_SPEED_FACTOR;
                float distance = math.sqrt(distanceSq);
                float stepDistance = math.min(
                    distance,
                    averageSpeed * math.max(0f, DeltaTime)
                );

                group.CurrentPosition += direction * stepDistance;
                group.IsMoving = distance - stepDistance <= ARRIVAL_DISTANCE
                    ? (byte)0
                    : (byte)1;

                if (group.IsMoving == 0)
                    group.CurrentPosition = group.Destination;
            }

            // Участники следуют к своим слотам, пока центр формации движется.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !FormationMemberLookup.HasComponent(memberEntity))
                {
                    continue;
                }

                UnitPlayerOrder order = PlayerOrderLookup[memberEntity];
                UnitFormationMember member = FormationMemberLookup[memberEntity];

                order.Destination = UnitFormationSlotUtility.CalculatePosition(
                    group,
                    member.SlotIndex
                );
                order.HasMoveOrder = 1;
                PlayerOrderLookup[memberEntity] = order;
            }
        }
    }
}