using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Запускает Hybrid A* только для новых одиночных приказов колёсной техники.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitMoveOrderSystem))]
    [UpdateBefore(typeof(UnitMovementIntentResolveSystem))]
    public partial struct UnitWheeledPathPlannerSystem : ISystem
    {
        private EntityQuery _plannerQuery;

        public void OnCreate(ref SystemState state)
        {
            _plannerQuery = state.GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovementConfiguration>(),
                ComponentType.ReadOnly<UnitMovementState>(),
                ComponentType.ReadWrite<UnitPlayerOrder>(),
                ComponentType.ReadWrite<UnitMovementPlanState>(),
                ComponentType.ReadWrite<UnitMovementWaypoint>()
            );
        }

        public void OnUpdate(ref SystemState state)
        {
            EntityManager entityManager = state.EntityManager;

            using NativeArray<Entity> entities =
                _plannerQuery.ToEntityArray(Allocator.Temp);

            // За один шаг симуляции обрабатываем не более одного нового маршрута.
            // Остальные запросы остаются в очереди до следующих шагов.
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    entityManager.GetComponentData<UnitPlayerOrder>(entity);

                UnitMovementPlanState planState =
                    entityManager.GetComponentData<UnitMovementPlanState>(entity);

                if (planState.ProcessedOrderRevision ==
                    order.OrderRevision)
                {
                    // Прибытие обрабатывается существующей системой приказов.
                    // После снятия приказа очищаем уже построенный маршрут.
                    if (order.HasMoveOrder == 0 &&
                        planState.Status != UnitMovementPlanStatus.Idle)
                    {
                        DynamicBuffer<UnitMovementWaypoint> completedWaypoints =
                            entityManager.GetBuffer<UnitMovementWaypoint>(entity);

                        completedWaypoints.Clear();
                        planState.Status = UnitMovementPlanStatus.Idle;
                        planState.ExpandedNodeCount = 0;

                        entityManager.SetComponentData(entity, planState);
                    }

                    continue;
                }

                planState.ProcessedOrderRevision = order.OrderRevision;
                planState.PlannedDestination = order.Destination;
                planState.ExpandedNodeCount = 0;

                DynamicBuffer<UnitMovementWaypoint> waypoints =
                    entityManager.GetBuffer<UnitMovementWaypoint>(entity);

                waypoints.Clear();

                if (order.HasMoveOrder == 0 ||
                    (order.OrderType != UnitPlayerOrderType.Move &&
                     order.OrderType != UnitPlayerOrderType.Retreat))
                {
                    planState.Status = UnitMovementPlanStatus.Idle;
                    entityManager.SetComponentData(entity, planState);
                    continue;
                }

                if (entityManager.HasComponent<UnitFormationMember>(entity))
                {
                    planState.Status = UnitMovementPlanStatus.Idle;
                    entityManager.SetComponentData(entity, planState);
                    continue;
                }

                UnitMovementConfiguration configuration =
                    entityManager.GetComponentData<UnitMovementConfiguration>(
                        entity
                    );

                if (configuration.Type != UnitMovementType.Wheeled)
                {
                    planState.Status = UnitMovementPlanStatus.Idle;
                    entityManager.SetComponentData(entity, planState);
                    continue;
                }

                UnitPosition position =
                    entityManager.GetComponentData<UnitPosition>(entity);

                UnitMovementState movementState =
                    entityManager.GetComponentData<UnitMovementState>(entity);

                planState.Status = UnitMovementPlanStatus.Requested;
                planState.StartPosition = position.Value;
                planState.StartHeading = math.normalizesafe(
                    movementState.Heading,
                    new float2(1f, 0f)
                );

                bool success = UnitHybridAStarPlanner.TryBuildPath(
                    position.Value,
                    movementState.Heading,
                    order.Destination,
                    configuration,
                    waypoints,
                    out int expandedNodeCount
                );

                planState.ExpandedNodeCount = expandedNodeCount;
                planState.Status = success
                    ? UnitMovementPlanStatus.Planned
                    : UnitMovementPlanStatus.Failed;

                entityManager.SetComponentData(entity, planState);

                if (success)
                {
                    UnityEngine.Debug.Log(
                        "Планировщик колёсной техники: маршрут построен. " +
                        "Точек: " + waypoints.Length +
                        ". Раскрыто узлов: " + expandedNodeCount + "."
                    );
                }
                else
                {
                    UnityEngine.Debug.LogWarning(
                        "Планировщик колёсной техники: маршрут не найден " +
                        "в пределах вычислительного лимита. Раскрыто узлов: " +
                        expandedNodeCount + "."
                    );
                }

                break;
            }
        }
    }
}