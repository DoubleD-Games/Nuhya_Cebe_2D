using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Удаляет отсутствующих участников, сортирует роли и переназначает слоты формаций.
    /// Выполняется в начале следующего кадра после playback EndSimulation ECB.
    /// </summary>
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial struct UnitFormationMaintenanceSystem : ISystem
    {
        private EntityQuery _formationQuery;

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitFormationGroup>();
            _formationQuery = state.EntityManager.CreateEntityQuery(
                ComponentType.ReadWrite<UnitFormationGroup>(),
                ComponentType.ReadWrite<UnitFormationMemberElement>()
            );
        }

        public void OnUpdate(ref SystemState state)
        {
            EntityManager entityManager = state.EntityManager;
            using NativeArray<Entity> groups =
                _formationQuery.ToEntityArray(Allocator.Temp);

            for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            {
                Entity groupEntity = groups[groupIndex];
                if (!entityManager.Exists(groupEntity))
                    continue;

                if (!entityManager.HasComponent<UnitFormationCombatState>(groupEntity))
                {
                    entityManager.AddComponentData(groupEntity,
                        new UnitFormationCombatState
                        {
                            Target = Entity.Null,
                            LastKnownTarget = Entity.Null,
                            LastKnownPosition = float2.zero,
                            TacticalDestination = float2.zero,
                            SearchDestination = float2.zero,
                            SearchElapsed = 0f,
                            SearchRadius = 0f,
                            SearchWaypointIndex = 0,
                            HasTarget = 0,
                            HasLastKnownPosition = 0,
                            HasTacticalDestination = 0,
                            IsSearching = 0,
                            HasSearchDestination = 0
                        });
                }

                DynamicBuffer<UnitFormationMemberElement> members =
                    entityManager.GetBuffer<UnitFormationMemberElement>(groupEntity);

                int memberIndex = 0;
                while (memberIndex < members.Length)
                {
                    Entity memberEntity = members[memberIndex].Value;
                    bool isValid =
                        entityManager.Exists(memberEntity) &&
                        entityManager.HasComponent<UnitFormationMember>(memberEntity) &&
                        entityManager.HasComponent<UnitPlayerOrder>(memberEntity);

                    if (isValid)
                    {
                        UnitFormationMember member =
                            entityManager.GetComponentData<UnitFormationMember>(memberEntity);
                        isValid = member.Group == groupEntity;
                    }

                    if (!isValid)
                    {
                        members.RemoveAt(memberIndex);
                        continue;
                    }

                    memberIndex++;
                }

                if (members.Length == 0)
                {
                    entityManager.DestroyEntity(groupEntity);
                    continue;
                }

                SortMembersByRole(entityManager, members);

                UnitFormationGroup group =
                    entityManager.GetComponentData<UnitFormationGroup>(groupEntity);

                UnitFormationSlotUtility.CalculateDimensions(
                    members.Length, group.FormationType,
                    out int columns, out int rows);

                group.MemberCount = members.Length;
                group.Columns = columns;
                group.Rows = rows;

                for (int slotIndex = 0; slotIndex < members.Length; slotIndex++)
                {
                    Entity memberEntity = members[slotIndex].Value;
                    UnitFormationMember member =
                        entityManager.GetComponentData<UnitFormationMember>(memberEntity);

                    member.SlotIndex = slotIndex;
                    entityManager.SetComponentData(memberEntity, member);

                    UnitPlayerOrder order =
                        entityManager.GetComponentData<UnitPlayerOrder>(memberEntity);

                    order.Destination =
                        UnitFormationSlotUtility.CalculatePosition(group, slotIndex);
                    order.HasMoveOrder = 1;
                    entityManager.SetComponentData(memberEntity, order);
                }

                entityManager.SetComponentData(groupEntity, group);
            }
        }

        private static void SortMembersByRole(
            EntityManager entityManager,
            DynamicBuffer<UnitFormationMemberElement> members)
        {
            // Пирамидальная сортировка ограничивает стоимость O(n log n).
            int count = members.Length;

            for (int start = count / 2 - 1; start >= 0; start--)
                SiftDown(entityManager, members, start, count);

            for (int end = count - 1; end > 0; end--)
            {
                UnitFormationMemberElement temp = members[0];
                members[0] = members[end];
                members[end] = temp;

                SiftDown(entityManager, members, 0, end);
            }
        }

        private static void SiftDown(
            EntityManager entityManager,
            DynamicBuffer<UnitFormationMemberElement> members,
            int root,
            int endExclusive)
        {
            while (true)
            {
                int child = root * 2 + 1;

                if (child >= endExclusive)
                    return;

                if (child + 1 < endExclusive &&
                    CompareMembers(
                        entityManager,
                        members[child].Value,
                        members[child + 1].Value
                    ) < 0)
                {
                    child++;
                }

                if (CompareMembers(
                    entityManager,
                    members[root].Value,
                    members[child].Value
                ) >= 0)
                {
                    return;
                }

                UnitFormationMemberElement temp = members[root];
                members[root] = members[child];
                members[child] = temp;

                root = child;
            }
        }

        private static int CompareMembers(
            EntityManager entityManager,
            Entity left,
            Entity right)
        {
            int leftPriority = GetMemberPriority(entityManager, left);
            int rightPriority = GetMemberPriority(entityManager, right);

            if (leftPriority != rightPriority)
                return leftPriority.CompareTo(rightPriority);

            if (left.Index != right.Index)
                return left.Index.CompareTo(right.Index);

            return left.Version.CompareTo(right.Version);
        }

        private static int GetMemberPriority(
            EntityManager entityManager,
            Entity memberEntity)
        {
            if (!entityManager.HasComponent<UnitRoleComponent>(memberEntity))
                return UnitRoleUtility.GetFormationPriority(UnitRole.Support);

            UnitRole role =
                entityManager.GetComponentData<UnitRoleComponent>(memberEntity).Value;

            return UnitRoleUtility.GetFormationPriority(role);
        }
    }
}