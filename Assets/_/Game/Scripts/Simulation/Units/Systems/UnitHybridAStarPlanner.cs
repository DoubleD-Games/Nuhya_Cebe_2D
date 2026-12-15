using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Ограниченный Hybrid A* для колёсной машины в свободном пространстве.
    /// </summary>
    internal static class UnitHybridAStarPlanner
    {
        private const int MAX_EXPANDED_NODES = 1536;
        private const int MAX_STORED_NODES = 10000;
        private const int HEADING_BINS = 32;

        private const float POSITION_CELL_SIZE = 0.75f;
        private const float GOAL_RADIUS = 1.0f;
        private const float REVERSE_COST_NEAR_GOAL = 1.15f;
        private const float REVERSE_COST_FAR_FROM_GOAL = 2.75f;
        private const float REVERSE_PREFERENCE_DISTANCE = 15f;
        private const float GEAR_CHANGE_COST = 2.0f;
        private const float STEERING_CHANGE_COST = 0.15f;
        private const float STEERING_MAGNITUDE_COST = 0.08f;
        private const float HEURISTIC_WEIGHT = 1.15f;
        private const float WHEEL_BASE_EPSILON = 0.001f;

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

            if (math.distance(startPosition, destination) <= GOAL_RADIUS)
                return true;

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

            float stepLength = math.clamp(
                wheelBase * 0.35f,
                0.5f,
                0.85f
            );

            using NativeList<UnitHybridAStarNode> nodes =
                new NativeList<UnitHybridAStarNode>(MAX_STORED_NODES, Allocator.Temp);

            using NativeList<int> openSet =
                new NativeList<int>(Allocator.Temp);

            using NativeList<int> reversePath =
                new NativeList<int>(Allocator.Temp);

            using NativeParallelHashMap<int4, float> bestCosts =
                new NativeParallelHashMap<int4, float>(
                    MAX_STORED_NODES * 2,
                    Allocator.Temp
                );

            float2 normalizedHeading = math.normalizesafe(
                startHeading,
                new float2(1f, 0f)
            );

            UnitHybridAStarNode startNode = new UnitHybridAStarNode
            {
                Position = startPosition,
                Heading = normalizedHeading,
                Gear = 0,
                SteeringAngle = 0f,
                TurnDirection = 0,
                TurnPhase = 0,
                ParentIndex = -1,
                Cost = 0f,
                EstimatedTotalCost =
                    math.distance(startPosition, destination) * HEURISTIC_WEIGHT
            };

            nodes.Add(startNode);
            UnitHybridAStarOpenSet.Push(openSet, nodes, 0);
            bestCosts.TryAdd(
                CreateStateKey(startPosition, normalizedHeading, 0, 0, 0),
                0f
            );

            int goalNodeIndex = -1;

            while (openSet.Length > 0 &&
                   expandedNodeCount < MAX_EXPANDED_NODES &&
                   nodes.Length < MAX_STORED_NODES)
            {
                int currentNodeIndex =
                    UnitHybridAStarOpenSet.PopMinimum(openSet, nodes);

                UnitHybridAStarNode currentNode =
                    nodes[currentNodeIndex];

                int4 currentKey = CreateStateKey(
                    currentNode.Position,
                    currentNode.Heading,
                    currentNode.Gear,
                    currentNode.TurnDirection,
                    currentNode.TurnPhase
                );

                if (bestCosts.TryGetValue(
                    currentKey,
                    out float bestKnownCost
                ) && currentNode.Cost > bestKnownCost + 0.0001f)
                {
                    continue;
                }

                if (math.distance(
                    currentNode.Position,
                    destination
                ) <= GOAL_RADIUS &&
                    currentNode.TurnPhase != 1)
                {
                    // Если манёвр уже начался, принимаем цель только после
                    // перехода на прямой участок. Исключение — цель прямо по курсу.
                    goalNodeIndex = currentNodeIndex;
                    break;
                }

                expandedNodeCount++;

                for (int gearIndex = 0; gearIndex < 2; gearIndex++)
                {
                    int gear = gearIndex == 0 ? 1 : -1;

                    // Пять уровней руления позволяют выбирать не только
                    // максимальную дугу, но и мягкие корректирующие повороты.
                    for (int steeringIndex = -2;
                         steeringIndex <= 2;
                         steeringIndex++)
                    {
                        float steeringAngle =
                            maximumSteeringAngle * (steeringIndex * 0.5f);

                        // После начала поворота запрещаем менять его сторону.
                        // Нулевое руление разрешено: машина может закончить дугу
                        // и продолжить движение прямо без S-образных коррекций.
                        int primitiveTurnDirection =
                            math.abs(steeringAngle) <= 0.0001f
                                ? 0
                                : gear * (steeringAngle > 0f ? 1 : -1);

                        if (currentNode.TurnDirection != 0 &&
                            primitiveTurnDirection != 0 &&
                            primitiveTurnDirection != currentNode.TurnDirection)
                        {
                            continue;
                        }

                        // Разрешаем только один манёвр поворота на маршруте:
                        // после перехода на прямое движение повторно рулить нельзя.
                        if (currentNode.TurnPhase == 2 &&
                            primitiveTurnDirection != 0)
                        {
                            continue;
                        }

                        int nextTurnDirection =
                            currentNode.TurnDirection != 0
                                ? currentNode.TurnDirection
                                : primitiveTurnDirection;

                        int nextTurnPhase = currentNode.TurnPhase;

                        if (nextTurnPhase == 0 &&
                            primitiveTurnDirection != 0)
                        {
                            nextTurnPhase = 1;
                        }
                        else if (nextTurnPhase == 1 &&
                                 primitiveTurnDirection == 0)
                        {
                            nextTurnPhase = 2;
                        }

                        IntegratePrimitive(
                            currentNode.Position,
                            currentNode.Heading,
                            gear,
                            steeringAngle,
                            wheelBase,
                            stepLength,
                            out float2 nextPosition,
                            out float2 nextHeading
                        );

                        float remainingDistance = math.distance(
                            nextPosition,
                            destination
                        );

                        float reverseCost = GetReverseCost(
                            remainingDistance,
                            configuration
                        );

                        float segmentCost = stepLength *
                            (gear < 0 ? reverseCost : 1f);

                        if (currentNode.Gear != 0 &&
                            currentNode.Gear != gear)
                        {
                            segmentCost += GEAR_CHANGE_COST;
                        }

                        segmentCost += math.abs(
                            steeringAngle - currentNode.SteeringAngle
                        ) * STEERING_CHANGE_COST;

                        // При прочих равных поиск предпочитает более прямой
                        // участок с меньшим углом руления.
                        float normalizedSteering = maximumSteeringAngle > 0.0001f
                            ? math.abs(steeringAngle) / maximumSteeringAngle
                            : 0f;

                        segmentCost += stepLength *
                            normalizedSteering *
                            normalizedSteering *
                            STEERING_MAGNITUDE_COST;

                        float candidateCost =
                            currentNode.Cost + segmentCost;

                        int4 key = CreateStateKey(
                            nextPosition,
                            nextHeading,
                            gear,
                            nextTurnDirection,
                            nextTurnPhase
                        );

                        if (bestCosts.TryGetValue(
                            key,
                            out float previousCost
                        ) && candidateCost >= previousCost - 0.0001f)
                        {
                            continue;
                        }

                        if (nodes.Length >= MAX_STORED_NODES)
                            break;

                        bestCosts.Remove(key);
                        bestCosts.TryAdd(key, candidateCost);

                        float heuristic = math.distance(
                            nextPosition,
                            destination
                        );

                        UnitHybridAStarNode nextNode =
                            new UnitHybridAStarNode
                            {
                                Position = nextPosition,
                                Heading = nextHeading,
                                Gear = gear,
                                SteeringAngle = steeringAngle,
                                TurnDirection = nextTurnDirection,
                                TurnPhase = nextTurnPhase,
                                ParentIndex = currentNodeIndex,
                                Cost = candidateCost,
                                EstimatedTotalCost =
                                    candidateCost +
                                    heuristic * HEURISTIC_WEIGHT
                            };

                        int nextNodeIndex = nodes.Length;
                        nodes.Add(nextNode);
                        UnitHybridAStarOpenSet.Push(openSet, nodes, nextNodeIndex);
                    }
                }
            }

            if (goalNodeIndex < 0)
                return false;

            int pathNodeIndex = goalNodeIndex;

            while (nodes[pathNodeIndex].ParentIndex >= 0)
            {
                reversePath.Add(pathNodeIndex);
                pathNodeIndex = nodes[pathNodeIndex].ParentIndex;
            }

            for (int i = reversePath.Length - 1; i >= 0; i--)
            {
                UnitHybridAStarNode node = nodes[reversePath[i]];

                output.Add(new UnitMovementWaypoint
                {
                    Position = node.Position,
                    Heading = node.Heading,
                    Gear = node.Gear,
                    SteeringAngle = node.SteeringAngle
                });
            }

            return true;
        }

        private static float GetReverseCost(
            float remainingDistance,
            in UnitMovementConfiguration configuration)
        {
            // На дальней дистанции учитываем низкую скорость заднего хода.
            // Возле цели разрешаем задний ход как точный манёвр позиционирования.
            float speedBasedReverseCost =
                configuration.MaxReverseSpeed > 0.001f
                    ? configuration.MaxForwardSpeed /
                      configuration.MaxReverseSpeed
                    : REVERSE_COST_FAR_FROM_GOAL;

            float farCost = math.clamp(
                speedBasedReverseCost,
                2.0f,
                REVERSE_COST_FAR_FROM_GOAL
            );

            float distanceFactor = math.saturate(
                remainingDistance / REVERSE_PREFERENCE_DISTANCE
            );

            return math.lerp(
                REVERSE_COST_NEAR_GOAL,
                farCost,
                distanceFactor
            );
        }

        private static int4 CreateStateKey(
            float2 position,
            float2 heading,
            int gear,
            int turnDirection,
            int turnPhase)
        {
            int x = (int)math.round(position.x / POSITION_CELL_SIZE);
            int y = (int)math.round(position.y / POSITION_CELL_SIZE);

            float angle = math.atan2(heading.y, heading.x);

            if (angle < 0f)
                angle += math.PI * 2f;

            int headingBin = (int)math.floor(
                angle / (math.PI * 2f) * HEADING_BINS + 0.5f
            ) % HEADING_BINS;

            // Передача и сторона начатого поворота входят в ключ состояния:
            // одинаковая поза с разной историей руления — разные состояния.
            int movementStateKey =
                (gear + 1) * 9 +
                (turnDirection + 1) * 3 +
                turnPhase;

            return new int4(x, y, headingBin, movementStateKey);
        }

        private static void IntegratePrimitive(
            float2 startPosition,
            float2 startHeading,
            int gear,
            float steeringAngle,
            float wheelBase,
            float distance,
            out float2 resultPosition,
            out float2 resultHeading)
        {
            const int SUBSTEPS = 4;

            float2 position = startPosition;
            float2 heading = startHeading;

            float stepDistance = distance / SUBSTEPS;
            float yawPerStep =
                gear * stepDistance *
                math.tan(steeringAngle) / wheelBase;

            for (int i = 0; i < SUBSTEPS; i++)
            {
                float halfYaw = yawPerStep * 0.5f;

                float sineHalf = math.sin(halfYaw);
                float cosineHalf = math.cos(halfYaw);

                float2 middleHeading = new float2(
                    heading.x * cosineHalf - heading.y * sineHalf,
                    heading.x * sineHalf + heading.y * cosineHalf
                );

                position += middleHeading * (gear * stepDistance);

                float sine = math.sin(yawPerStep);
                float cosine = math.cos(yawPerStep);

                heading = math.normalizesafe(
                    new float2(
                        heading.x * cosine - heading.y * sine,
                        heading.x * sine + heading.y * cosine
                    ),
                    heading
                );
            }

            resultPosition = position;
            resultHeading = heading;
        }
    }
}