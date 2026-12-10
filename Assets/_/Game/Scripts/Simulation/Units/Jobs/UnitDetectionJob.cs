using ModernWarfareRTS.Simulation.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Параллельная задача обнаружения вражеских юнитов.
/// </summary>
[BurstCompile]
[WithAll(typeof(UnitTag))]
public partial struct UnitDetectionJob : IJobEntity
{
    /// <summary>
    /// Пространственная сетка, доступная только для чтения.
    /// </summary>
    [ReadOnly]
    public NativeParallelMultiHashMap<int2, Entity>.ReadOnly Cells;

    /// <summary>
    /// Доступ к позициям потенциальных целей.
    /// </summary>
    [ReadOnly]
    public ComponentLookup<UnitPosition> PositionLookup;

    /// <summary>
    /// Доступ к принадлежности юнитов к командам.
    /// </summary>
    [ReadOnly]
    public ComponentLookup<UnitTeam> TeamLookup;

    /// <summary>
    /// Обратный размер ячейки пространственной сетки.
    /// </summary>
    public float InverseCellSize;

    /// <summary>
    /// Ищет противников в радиусе обнаружения текущего юнита.
    /// </summary>
    private void Execute(
        Entity entity,
        in UnitPosition position,
        in UnitDetectionRange detectionRange,
        in UnitTeam team,
        DynamicBuffer<UnitDetectedTarget> detectedTargets)
    {
        // Удаляем результаты предыдущего обнаружения.
        detectedTargets.Clear();

        float radius = detectionRange.Radius;

        if (radius <= 0f)
            return;

        float radiusSquared = radius * radius;

        int2 centerCell = (int2)math.floor(
            position.Value * InverseCellSize
        );

        // Определяем количество ячеек, которые необходимо проверить.
        int cellRadius = (int)math.ceil(
            radius * InverseCellSize
        );

        // Проверяем все ячейки вокруг текущего юнита.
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
                    // Не обнаруживаем самого себя.
                    if (candidate == entity)
                        continue;

                    // Пропускаем сущности без необходимых компонентов.
                    if (!PositionLookup.HasComponent(candidate) ||
                        !TeamLookup.HasComponent(candidate))
                    {
                        continue;
                    }

                    // Не считаем союзников противниками.
                    UnitTeam candidateTeam = TeamLookup[candidate];

                    if (candidateTeam.Value == team.Value)
                        continue;

                    // Проверяем точное расстояние между юнитами.
                    float2 delta =
                        PositionLookup[candidate].Value - position.Value;

                    if (math.lengthsq(delta) <= radiusSquared)
                    {
                        detectedTargets.Add(
                            new UnitDetectedTarget
                            {
                                Value = candidate
                            }
                        );
                    }
                }
                while (Cells.TryGetNextValue(
                    out candidate,
                    ref iterator
                ));
            }
        }
    }
}
