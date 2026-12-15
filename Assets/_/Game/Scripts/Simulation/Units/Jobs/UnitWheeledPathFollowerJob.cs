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
        private const float WAYPOINT_REACHED_DISTANCE = 0.05f;
        private const float WAYPOINT_CROSS_TRACK_LIMIT = 0.55f;
        private const float FINAL_ARRIVAL_DISTANCE = 0.65f;
        private const float FINAL_STOP_SPEED = 0.15f;
        private const float SPEED_EPSILON = 0.05f;
        private const float WHEEL_BASE_EPSILON = 0.001f;

        public void Execute(
            in UnitPosition position,
            in UnitMovementConfiguration configuration,
            in UnitMovementState movementState,
            ref UnitPlayerOrder playerOrder,
            ref UnitMovementPlanState planState,
            DynamicBuffer<UnitMovementWaypoint> waypoints,
            ref UnitMovementIntent intent)
        {
            if (planState.Status != UnitMovementPlanStatus.Planned ||
                playerOrder.HasMoveOrder == 0)
            {
                intent.HasPlannedMovement = 0;
                intent.PlannedSpeed = 0f;

                // Если поиск не смог построить маршрут, не разрешаем
                // незаметно перейти на прямое движение через препятствия/углы.
                if (planState.Status == UnitMovementPlanStatus.Failed &&
                    playerOrder.HasMoveOrder != 0)
                {
                    intent.Direction = float2.zero;
                    intent.Priority = UnitMovementIntent.PriorityHold;
                }

                return;
            }

            if (waypoints.Length == 0)
            {
                CompleteOrder(
                    ref playerOrder,
                    ref planState,
                    ref intent
                );
                return;
            }

            int waypointIndex = math.clamp(
                planState.CurrentWaypointIndex,
                0,
                waypoints.Length
            );

            float reachedDistanceSq =
                WAYPOINT_REACHED_DISTANCE * WAYPOINT_REACHED_DISTANCE;

            while (waypointIndex < waypoints.Length)
            {
                UnitMovementWaypoint candidate = waypoints[waypointIndex];

                bool reachedByDistance = math.distancesq(
                    position.Value,
                    candidate.Position
                ) <= reachedDistanceSq;

                bool reachedByPassing = HasPassedWaypoint(
                    position.Value,
                    planState,
                    waypoints,
                    waypointIndex,
                    candidate
                );

                if (!reachedByDistance && !reachedByPassing)
                    break;

                waypointIndex++;
            }

            planState.CurrentWaypointIndex = waypointIndex;

            // Последний участок маршрута доводит машину непосредственно
            // до приказанной позиции, а не только до последнего узла поиска.
            if (waypointIndex >= waypoints.Length)
            {
                UnitMovementWaypoint lastWaypoint =
                    waypoints[waypoints.Length - 1];

                float2 destinationDelta =
                    planState.PlannedDestination - position.Value;

                float destinationDistance = math.length(destinationDelta);
                float speed = math.abs(movementState.CurrentSpeed);

                if (destinationDistance <= FINAL_ARRIVAL_DISTANCE &&
                    speed <= FINAL_STOP_SPEED)
                {
                    CompleteOrder(
                        ref playerOrder,
                        ref planState,
                        ref intent
                    );
                    return;
                }

                int finalGear = lastWaypoint.Gear < 0 ? -1 : 1;
                float2 desiredBodyHeading = math.normalizesafe(
                    destinationDelta * finalGear,
                    lastWaypoint.Heading
                );

                float2 currentHeading = math.normalizesafe(
                    movementState.Heading,
                    lastWaypoint.Heading
                );

                float signedHeadingError = math.atan2(
                    currentHeading.x * desiredBodyHeading.y -
                    currentHeading.y * desiredBodyHeading.x,
                    math.dot(currentHeading, desiredBodyHeading)
                );

                float lookAhead = math.max(
                    destinationDistance,
                    FINAL_ARRIVAL_DISTANCE
                );

                float curvature =
                    2f * math.sin(signedHeadingError) / lookAhead;

                float wheelBase = math.max(
                    WHEEL_BASE_EPSILON,
                    configuration.WheelBase
                );

                float steeringAngle = math.atan(
                    wheelBase * curvature * finalGear
                );

                float maximumSteeringAngle =
                    math.abs(configuration.MaxSteeringAngle);

                steeringAngle = math.clamp(
                    steeringAngle,
                    -maximumSteeringAngle,
                    maximumSteeringAngle
                );

                float braking = math.max(0.01f, configuration.Braking);
                float remainingTravelDistance = math.max(
                    0f,
                    destinationDistance - FINAL_ARRIVAL_DISTANCE * 0.5f
                );

                float brakingLimitedSpeed = math.sqrt(
                    2f * braking * remainingTravelDistance
                );

                float gearMaximumSpeed = finalGear > 0
                    ? configuration.MaxForwardSpeed
                    : configuration.MaxReverseSpeed;

                intent.Direction = desiredBodyHeading * finalGear;
                intent.Priority = UnitMovementIntent.PriorityPlayerOrder;
                intent.HasPlannedMovement = 1;
                intent.PlannedGear = finalGear;
                intent.PlannedSteeringAngle = steeringAngle;
                intent.PlannedSpeed = math.min(
                    math.max(0f, gearMaximumSpeed),
                    brakingLimitedSpeed
                );

                return;
            }

            UnitMovementWaypoint waypoint = waypoints[waypointIndex];
            int gear = waypoint.Gear < 0 ? -1 : 1;

            float2 heading = math.normalizesafe(
                waypoint.Heading,
                new float2(1f, 0f)
            );

            float targetSpeed = gear > 0
                ? configuration.MaxForwardSpeed
                : configuration.MaxReverseSpeed;

            // Перед сменой передачи заранее снижаем скорость,
            // чтобы не проскочить точку переключения.
            bool nextWaypointChangesGear =
                waypointIndex + 1 < waypoints.Length &&
                (waypoints[waypointIndex + 1].Gear < 0) != (gear < 0);

            if (nextWaypointChangesGear)
            {
                float distanceToWaypoint = math.distance(
                    position.Value,
                    waypoint.Position
                );

                float braking = math.max(0.01f, configuration.Braking);
                float brakingDistance = math.max(
                    0f,
                    distanceToWaypoint - WAYPOINT_REACHED_DISTANCE * 0.75f
                );

                float brakingLimitedSpeed = math.sqrt(
                    2f * braking * brakingDistance
                );

                targetSpeed = math.min(
                    targetSpeed,
                    brakingLimitedSpeed
                );
            }

            // На прямом участке заранее ограничиваем скорость по расстоянию
            // до конечной точки, чтобы машина не проскочила приказанную позицию.
            if (math.abs(waypoint.SteeringAngle) <= 0.0001f)
            {
                float distanceToDestination = math.distance(
                    position.Value,
                    planState.PlannedDestination
                );

                float braking = math.max(0.01f, configuration.Braking);
                float brakingDistance = math.max(
                    0f,
                    distanceToDestination - FINAL_ARRIVAL_DISTANCE * 0.5f
                );

                float brakingLimitedSpeed = math.sqrt(
                    2f * braking * brakingDistance
                );

                targetSpeed = math.min(
                    targetSpeed,
                    brakingLimitedSpeed
                );
            }

            intent.Direction = heading * gear;
            intent.Priority = UnitMovementIntent.PriorityPlayerOrder;
            intent.HasPlannedMovement = 1;
            intent.PlannedGear = gear;
            intent.PlannedSteeringAngle = waypoint.SteeringAngle;
            intent.PlannedSpeed = math.max(0f, targetSpeed);
        }

        private static bool HasPassedWaypoint(
            float2 currentPosition,
            in UnitMovementPlanState planState,
            DynamicBuffer<UnitMovementWaypoint> waypoints,
            int waypointIndex,
            in UnitMovementWaypoint waypoint)
        {
            float2 previousPosition = waypointIndex == 0
                ? planState.StartPosition
                : waypoints[waypointIndex - 1].Position;

            float2 segment = waypoint.Position - previousPosition;
            float segmentLengthSq = math.lengthsq(segment);

            if (segmentLengthSq <= 0.0001f)
                return false;

            float2 fromStart = currentPosition - previousPosition;
            float projection = math.dot(fromStart, segment) /
                segmentLengthSq;

            if (projection < 1f)
                return false;

            float2 closestPoint = previousPosition +
                segment * math.saturate(projection);

            return math.distancesq(
                currentPosition,
                closestPoint
            ) <= WAYPOINT_CROSS_TRACK_LIMIT *
                 WAYPOINT_CROSS_TRACK_LIMIT;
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
            intent.PlannedSpeed = 0f;
        }
    }
}