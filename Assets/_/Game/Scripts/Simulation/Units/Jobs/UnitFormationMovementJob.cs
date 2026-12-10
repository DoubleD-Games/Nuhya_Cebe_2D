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

        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        public float DeltaTime;

        public void Execute(
            Entity groupEntity,
            ref UnitFormationGroup group)
        {
            if (group.IsMoving == 0 ||
                !MembersLookup.HasBuffer(groupEntity))
            {
                return;
            }

            DynamicBuffer<UnitFormationMemberElement> members =
                MembersLookup[groupEntity];

            if (members.Length == 0)
            {
                group.IsMoving = 0;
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

                UnitMovement movement =
                    MovementLookup[memberEntity];

                float speed = math.max(0f, movement.Speed);

                speedSum += speed;
                velocitySum += movement.Direction * speed;
                validMemberCount++;
            }

            if (validMemberCount == 0)
                return;

            float2 toDestination =
                group.Destination - group.CurrentPosition;

            float distanceSq = math.lengthsq(toDestination);

            if (distanceSq > DIRECTION_EPSILON_SQ)
            {
                float2 directionToDestination =
                    math.normalizesafe(toDestination);

                float velocityLengthSq = math.lengthsq(velocitySum);

                // Ориентируем фронт по фактическому движению группы.
                // Если юниты пока не движутся, сохраняем курс к приказу.
                if (velocityLengthSq > DIRECTION_EPSILON_SQ)
                {
                    group.Forward =
                        math.normalizesafe(velocitySum, directionToDestination);
                }
                else
                {
                    group.Forward = directionToDestination;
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
                    group.CurrentPosition = group.Destination;
                    group.IsMoving = 0;
                }
            }
            else
            {
                group.CurrentPosition = group.Destination;
                group.IsMoving = 0;
            }

            // Пока центр группы движется, каждый участник продолжает
            // следовать за своим слотом, даже если ранее уже достиг его.
            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity))
                    continue;

                UnitPlayerOrder order =
                    PlayerOrderLookup[memberEntity];

                UnitFormationMember member;
                // Индекс слота хранится на самом юните.
                // Буфер группы содержит только ссылки на участников.
                if (!SystemAPIHasFormationMember(memberEntity))
                    continue;

                member = FormationMemberLookup[memberEntity];

                order.Destination =
                    UnitFormationSlotUtility.CalculatePosition(
                        group,
                        member.SlotIndex
                    );

                order.HasMoveOrder = 1;
                PlayerOrderLookup[memberEntity] = order;
            }
        }

        [ReadOnly]
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        private bool SystemAPIHasFormationMember(Entity entity)
        {
            return FormationMemberLookup.HasComponent(entity);
        }
    }
}
