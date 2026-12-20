using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMoveOrderJob : IJobEntity
    {
        private const float ARRIVAL_DISTANCE = 0.5f;
        private const float WHEELED_ARRIVAL_BUFFER = 0.35f;

        [ReadOnly]
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        public void Execute(
            Entity entity,
            in UnitPosition position,
            in UnitMovementConfiguration movementConfiguration,
            in UnitMovementState movementState,
            in UnitMovementPlanState movementPlanState,
            ref UnitPlayerOrder playerOrder,
            ref UnitMovementIntent intent)
        {
            if (playerOrder.HasMoveOrder == 0)
                return;

            // Для одиночной колёсной техники ждём результат Hybrid A*.
            // Если поиск завершился неудачей, не подменяем маршрут прямой линией.
            bool isWheeledSingle =
                movementConfiguration.Type == UnitMovementType.Wheeled &&
                !FormationMemberLookup.HasComponent(entity);

            if (isWheeledSingle &&
                (movementPlanState.ProcessedOrderRevision != playerOrder.OrderRevision ||
                 movementPlanState.Status == UnitMovementPlanStatus.Failed))
            {
                intent.Direction = float2.zero;
                intent.DesiredDistance = 0f;
                intent.Priority = UnitMovementIntent.PriorityHold;
                return;
            }

            // Колёсная техника с готовым маршрутом управляется контроллером waypoint.
            if (movementConfiguration.Type == UnitMovementType.Wheeled &&
                movementPlanState.Status == UnitMovementPlanStatus.Planned)
            {
                return;
            }

            float2 delta = playerOrder.Destination - position.Value;
            float distanceSq = math.lengthsq(delta);
            float distance = math.sqrt(distanceSq);
            float arrivalDistance = ARRIVAL_DISTANCE;

            // Учитываем тормозной путь колёсной машины, чтобы она не проскочила точку.
            if (movementConfiguration.Type == UnitMovementType.Wheeled &&
                !FormationMemberLookup.HasComponent(entity))
            {
                float braking = math.max(0.01f, movementConfiguration.Braking);
                float speed = math.abs(movementState.CurrentSpeed);
                float stoppingDistance = speed * speed / (2f * braking);

                arrivalDistance = math.max(
                    ARRIVAL_DISTANCE,
                    stoppingDistance + WHEELED_ARRIVAL_BUFFER
                );
            }

            if (distanceSq <= arrivalDistance * arrivalDistance)
            {
                intent.Direction = float2.zero;
                intent.DesiredDistance = 0f;
                intent.Priority = UnitMovementIntent.PriorityPlayerOrder;
                playerOrder.HasMoveOrder = 0;
                return;
            }

            intent.Direction = math.normalizesafe(delta);
            intent.DesiredDistance = distance;
            intent.Priority = UnitMovementIntent.PriorityPlayerOrder;
        }
    }
}