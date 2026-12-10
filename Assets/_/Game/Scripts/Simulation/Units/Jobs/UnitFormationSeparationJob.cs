using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Корректирует направление движения, чтобы союзные юниты не сближались слишком сильно.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitFormationSeparationJob : IJobEntity
    {
        private const float SEARCH_RADIUS = 1.65f;
        private const float MINIMUM_DISTANCE = 1.1f;
        private const float SEPARATION_STRENGTH = 1.25f;
        private const float DISTANCE_EPSILON_SQ = 0.000001f;

        [ReadOnly]
        public NativeParallelMultiHashMap<int2, Entity>.ReadOnly Cells;

        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> TeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        public float InverseCellSize;

        public void Execute(
            Entity entity,
            in UnitPosition position,
            in UnitTeam team,
            ref UnitMovementIntent intent)
        {
            // Не меняем остановку, удержание позиции и юнитов без команды движения.
            if (intent.Priority == UnitMovementIntent.PriorityHold ||
                math.lengthsq(intent.Direction) <= DISTANCE_EPSILON_SQ)
            {
                return;
            }

            float minimumDistanceSq =
                MINIMUM_DISTANCE * MINIMUM_DISTANCE;

            int2 centerCell = (int2)math.floor(
                position.Value * InverseCellSize
            );

            int cellRadius = (int)math.ceil(
                SEARCH_RADIUS * InverseCellSize
            );

            float2 separation = float2.zero;

            // Проверяем только ближайшие ячейки пространственной сетки.
            for (int x = -cellRadius; x <= cellRadius; x++)
            {
                for (int y = -cellRadius; y <= cellRadius; y++)
                {
                    int2 cell = centerCell + new int2(x, y);

                    NativeParallelMultiHashMapIterator<int2> iterator;

                    if (!Cells.TryGetFirstValue(
                        cell,
                        out Entity candidate,
                        out iterator))
                    {
                        continue;
                    }

                    do
                    {
                        if (candidate == entity ||
                            !PositionLookup.HasComponent(candidate) ||
                            !TeamLookup.HasComponent(candidate))
                        {
                            continue;
                        }

                        // Избегаем столкновений со своими союзниками.
                        if (TeamLookup[candidate].Value != team.Value)
                            continue;

                        float2 delta =
                            position.Value -
                            PositionLookup[candidate].Value;

                        float distanceSq = math.lengthsq(delta);

                        if (distanceSq >= minimumDistanceSq)
                            continue;

                        float distance = math.sqrt(distanceSq);
                        float2 awayDirection;

                        if (distanceSq <= DISTANCE_EPSILON_SQ)
                        {
                            // Детерминированно разводим юнитов,
                            // оказавшихся в одной точке.
                            float2 perpendicular = new float2(
                                -intent.Direction.y,
                                intent.Direction.x
                            );

                            awayDirection = entity.Index < candidate.Index
                                ? perpendicular
                                : -perpendicular;
                        }
                        else
                        {
                            awayDirection = delta / distance;
                        }

                        float influence =
                            1f - distance / MINIMUM_DISTANCE;

                        float weight = 0.65f;

                        if (FormationMemberLookup.HasComponent(entity) &&
                            FormationMemberLookup.HasComponent(candidate))
                        {
                            UnitFormationMember selfMember =
                                FormationMemberLookup[entity];

                            UnitFormationMember otherMember =
                                FormationMemberLookup[candidate];

                            if (selfMember.Group == otherMember.Group)
                                weight = 1.25f;
                        }

                        separation +=
                            awayDirection * influence * weight;
                    }
                    while (Cells.TryGetNextValue(
                        out candidate,
                        ref iterator
                    ));
                }
            }

            if (math.lengthsq(separation) <= DISTANCE_EPSILON_SQ)
                return;

            // Сохраняем движение к слоту, добавляя мягкую коррекцию от столкновений.
            intent.Direction = math.normalizesafe(
                intent.Direction +
                separation * SEPARATION_STRENGTH,
                intent.Direction
            );
        }
    }
}
