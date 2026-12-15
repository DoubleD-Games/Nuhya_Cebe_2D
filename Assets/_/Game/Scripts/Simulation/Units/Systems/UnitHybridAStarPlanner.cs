using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Строит маршрут колёсной машины в свободном пространстве:
    /// один поворот постоянного радиуса, затем прямой участок.
    /// </summary>
    internal static class UnitHybridAStarPlanner
    {
        private const float DISTANCE_EPSILON = 0.01f;
        private const float ARC_POINT_SPACING = 0.65f;
        private const float STRAIGHT_POINT_SPACING = 1.5f;
        private const float DIRECT_PATH_LATERAL_TOLERANCE = 0.2f;
        private const float WHEEL_BASE_EPSILON = 0.001f;
        private const float REVERSE_ROUTE_COST = 2.75f;
        private const float MAXIMUM_SINGLE_TURN_SWEEP = 3.14159265f;

        public static bool TryBuildPath(
            float2 startPosition,
            float2 startHeading,
            float2 destination,
            in UnitMovementConfiguration configuration,
            DynamicBuffer<UnitMovementWaypoint> output,
            out int expandedNodeCount)
        {
            expandedNodeCount = 0;
            output.Clear();

            float2 heading = math.normalizesafe(
                startHeading,
                new float2(1f, 0f)
            );

            float2 toDestination = destination - startPosition;
            float distance = math.length(toDestination);

            if (distance <= DISTANCE_EPSILON)
                return true;

            float2 directionToDestination = toDestination / distance;

            // Если цель находится практически по курсу вперёд или назад,
            // машине не нужно выполнять дугу.
            for (int gearIndex = 0; gearIndex < 2; gearIndex++)
            {
                int gear = gearIndex == 0 ? 1 : -1;
                float2 travelHeading = heading * gear;

                float forwardAlignment = math.dot(
                    travelHeading,
                    directionToDestination
                );

                float lateralError = math.abs(
                    travelHeading.x * toDestination.y -
                    travelHeading.y * toDestination.x
                );

                if (forwardAlignment > 0f &&
                    lateralError <= DIRECT_PATH_LATERAL_TOLERANCE)
                {
                    AddStraightPath(
                        startPosition,
                        destination,
                        heading,
                        gear,
                        output
                    );

                    return true;
                }
            }

            float wheelBase = math.max(
                WHEEL_BASE_EPSILON,
                configuration.WheelBase
            );

            float maximumSteeringAngle = math.clamp(
                math.abs(configuration.MaxSteeringAngle),
                0f,
                math.radians(45f)
            );

            if (maximumSteeringAngle <= 0.0001f)
                return false;

            float radiusFromSteering =
                wheelBase / math.tan(maximumSteeringAngle);

            // Учитываем и предел руления, и заданный для модели минимальный радиус.
            float radius = math.max(
                radiusFromSteering,
                math.max(0f, configuration.MinTurnRadius)
            );

            if (!math.isfinite(radius) || radius <= DISTANCE_EPSILON)
                return false;

            float actualSteeringAngle = math.atan(wheelBase / radius);

            bool foundRoute = false;
            float bestRouteCost = float.MaxValue;
            float bestSweep = 0f;
            float2 bestCenter = float2.zero;
            float2 bestTangentPoint = float2.zero;
            float2 bestTravelHeading = float2.zero;
            int bestGear = 1;
            int bestTurnDirection = 1;

            // Проверяем поворот в обе стороны и движение вперёд/назад.
            for (int gearIndex = 0; gearIndex < 2; gearIndex++)
            {
                int gear = gearIndex == 0 ? 1 : -1;
                float2 initialTravelHeading = heading * gear;

                float2 leftNormal = new float2(
                    -initialTravelHeading.y,
                    initialTravelHeading.x
                );

                for (int turnIndex = 0; turnIndex < 2; turnIndex++)
                {
                    int turnDirection = turnIndex == 0 ? 1 : -1;

                    float2 center = startPosition +
                        leftNormal * (radius * turnDirection);

                    float2 centerToDestination =
                        destination - center;

                    float centerDistance = math.length(
                        centerToDestination
                    );

                    // Касательная существует только для точки вне окружности.
                    if (centerDistance <= radius + DISTANCE_EPSILON)
                        continue;

                    float baseAngle = math.atan2(
                        centerToDestination.y,
                        centerToDestination.x
                    );

                    float tangentOffset = math.acos(
                        math.clamp(radius / centerDistance, -1f, 1f)
                    );

                    for (int tangentIndex = 0;
                         tangentIndex < 2;
                         tangentIndex++)
                    {
                        float radialAngle = baseAngle +
                            (tangentIndex == 0
                                ? tangentOffset
                                : -tangentOffset);

                        float2 radial = new float2(
                            math.cos(radialAngle),
                            math.sin(radialAngle)
                        );

                        float2 tangentPoint =
                            center + radial * radius;

                        float2 tangentTravelHeading = turnDirection > 0
                            ? new float2(-radial.y, radial.x)
                            : new float2(radial.y, -radial.x);

                        float2 tangentToDestination =
                            destination - tangentPoint;

                        float tangentLength = math.length(
                            tangentToDestination
                        );

                        if (tangentLength <= DISTANCE_EPSILON)
                            continue;

                        float2 straightHeading =
                            tangentToDestination / tangentLength;

                        // Отбрасываем касательную, направленную от цели.
                        if (math.dot(
                            tangentTravelHeading,
                            straightHeading
                        ) < 0.999f)
                        {
                            continue;
                        }

                        float initialRadialAngle = math.atan2(
                            -leftNormal.y * turnDirection,
                            -leftNormal.x * turnDirection
                        );

                        float sweep = GetDirectedSweep(
                            initialRadialAngle,
                            radialAngle,
                            turnDirection
                        );

                        // Не допускаем длинные петли: для текущей свободной
                        // карты выбираем только один поворот не более 180 градусов.
                        if (sweep <= 0.0001f ||
                            sweep > MAXIMUM_SINGLE_TURN_SWEEP)
                        {
                            continue;
                        }

                        float arcLength = radius * sweep;
                        float routeCost = arcLength + tangentLength *
                            (gear < 0 ? REVERSE_ROUTE_COST : 1f);

                        if (routeCost >= bestRouteCost)
                            continue;

                        foundRoute = true;
                        bestRouteCost = routeCost;
                        bestSweep = sweep;
                        bestCenter = center;
                        bestTangentPoint = tangentPoint;
                        bestTravelHeading = tangentTravelHeading;
                        bestGear = gear;
                        bestTurnDirection = turnDirection;
                    }
                }
            }

            if (!foundRoute)
                return false;

            AddArcPath(
                startPosition,
                bestCenter,
                radius,
                bestSweep,
                bestTurnDirection,
                bestGear,
                actualSteeringAngle,
                output
            );

            AddStraightPath(
                bestTangentPoint,
                destination,
                bestTravelHeading * bestGear,
                bestGear,
                output
            );

            return output.Length > 0;
        }

        private static void AddArcPath(
            float2 startPosition,
            float2 center,
            float radius,
            float sweep,
            int turnDirection,
            int gear,
            float maximumSteeringAngle,
            DynamicBuffer<UnitMovementWaypoint> output)
        {
            float2 initialRadial = startPosition - center;
            float initialAngle = math.atan2(
                initialRadial.y,
                initialRadial.x
            );

            float arcLength = radius * sweep;
            int pointCount = math.max(
                1,
                (int)math.ceil(arcLength / ARC_POINT_SPACING)
            );

            float steeringAngle =
                turnDirection * gear * maximumSteeringAngle;

            for (int i = 1; i <= pointCount; i++)
            {
                float progress = (float)i / pointCount;
                float radialAngle = initialAngle +
                    turnDirection * sweep * progress;

                float2 radial = new float2(
                    math.cos(radialAngle),
                    math.sin(radialAngle)
                );

                float2 travelHeading = turnDirection > 0
                    ? new float2(-radial.y, radial.x)
                    : new float2(radial.y, -radial.x);

                float2 bodyHeading = travelHeading * gear;

                output.Add(new UnitMovementWaypoint
                {
                    Position = center + radial * radius,
                    Heading = bodyHeading,
                    Gear = gear,
                    SteeringAngle = steeringAngle
                });
            }
        }

        private static void AddStraightPath(
            float2 startPosition,
            float2 destination,
            float2 bodyHeading,
            int gear,
            DynamicBuffer<UnitMovementWaypoint> output)
        {
            float distance = math.distance(
                startPosition,
                destination
            );

            if (distance <= DISTANCE_EPSILON)
                return;

            int pointCount = math.max(
                1,
                (int)math.ceil(distance / STRAIGHT_POINT_SPACING)
            );

            float2 normalizedHeading = math.normalizesafe(
                bodyHeading,
                new float2(1f, 0f)
            );

            for (int i = 1; i <= pointCount; i++)
            {
                float progress = (float)i / pointCount;

                output.Add(new UnitMovementWaypoint
                {
                    Position = math.lerp(
                        startPosition,
                        destination,
                        progress
                    ),
                    Heading = normalizedHeading,
                    Gear = gear,
                    SteeringAngle = 0f
                });
            }
        }

        private static float GetDirectedSweep(
            float startAngle,
            float endAngle,
            int direction)
        {
            float sweep = direction > 0
                ? endAngle - startAngle
                : startAngle - endAngle;

            sweep %= math.PI * 2f;

            if (sweep < 0f)
                sweep += math.PI * 2f;

            return sweep;
        }
    }
}