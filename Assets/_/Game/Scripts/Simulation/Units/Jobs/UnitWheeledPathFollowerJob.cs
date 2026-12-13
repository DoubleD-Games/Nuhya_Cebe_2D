using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выбирает текущую точку маршрута и передаёт её параметры контроллеру движения.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitWheeledPathFollowerJob : IJobEntity
    {
        private const float WAYPOINT_REACHED_DISTANCE = 0.3f;

        public void Execute(
            in UnitPosition position,
            ref UnitPlayerOrder playerOrder,
            ref UnitMovementPlanState planState,
            DynamicBuffer<UnitMovementWaypoint> waypoints,
            ref UnitMovementIntent intent)
        {
            if (planState.Status != UnitMovementPlanStatus.Planned ||
                playerOrder.HasMoveOrder == 0)
            {
                intent.HasPlannedMovement = 0;
                return;
            }

            if (waypoints.Length == 0)
            {
                CompleteOrder(ref playerOrder, ref planState, ref intent);
                return;
            }

            int waypointIndex = math.clamp(
                planState.CurrentWaypointIndex,
                0,
                waypoints.Length
            );

            float reachedDistanceSq =
                WAYPOINT_REACHED_DISTANCE * WAYPOINT_REACHED_DISTANCE;

            // Точки идут в порядке движения. Продвигаемся по буферу,
            // только когда машина действительно достигла текущей точки.
            while (waypointIndex < waypoints.Length)
            {
                UnitMovementWaypoint candidate = waypoints[waypointIndex];

                if (math.distancesq(
                    position.Value,
                    candidate.Position
                ) > reachedDistanceSq)
                {
                    break;
                }

                waypointIndex++;
            }

            planState.CurrentWaypointIndex = waypointIndex;

            if (waypointIndex >= waypoints.Length)
            {
                CompleteOrder(ref playerOrder, ref planState, ref intent);
                return;
            }

            UnitMovementWaypoint waypoint = waypoints[waypointIndex];
            int gear = waypoint.Gear < 0 ? -1 : 1;

            // Направление здесь нужно для совместимости с общим контрактом
            // намерения. Фактическая передача и угол руления передаются отдельно.
            float2 heading = math.normalizesafe(
                waypoint.Heading,
                new float2(1f, 0f)
            );

            intent.Direction = heading * gear;
            intent.Priority = UnitMovementIntent.PriorityPlayerOrder;
            intent.HasPlannedMovement = 1;
            intent.PlannedGear = gear;
            intent.PlannedSteeringAngle = waypoint.SteeringAngle;
        }

        private static void CompleteOrder(
            ref UnitPlayerOrder playerOrder,
            ref UnitMovementPlanState planState,
            ref UnitMovementIntent intent)
        {
            playerOrder.HasMoveOrder = 0;

            if (playerOrder.OrderType == UnitPlayerOrderType.Retreat)
                playerOrder.OrderType = UnitPlayerOrderType.Hold;

            planState.CurrentWaypointIndex = 0;

            intent.Direction = float2.zero;
            intent.Priority = UnitMovementIntent.PriorityHold;
            intent.HasPlannedMovement = 0;
            intent.PlannedGear = 0;
            intent.PlannedSteeringAngle = 0f;
        }
    }
}