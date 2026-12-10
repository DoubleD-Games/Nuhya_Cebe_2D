
using ModernWarfareRTS.Simulation.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Задача параллельного заполнения пространственной сетки юнитами.
/// </summary>
[BurstCompile]
[WithAll(typeof(UnitTag))]
public partial struct SpatialGridBuildJob : IJobEntity
{
    /// <summary>
    /// Параллельный доступ к контейнеру пространственной сетки.
    /// </summary>
    public NativeParallelMultiHashMap<int2, Entity>.ParallelWriter Cells;

    /// <summary>
    /// Обратный размер ячейки для ускорения вычислений.
    /// </summary>
    public float InverseCellSize;

    /// <summary>
    /// Добавляет юнита в ячейку, соответствующую его мировой позиции.
    /// </summary>
    private void Execute(Entity entity, in UnitPosition unitPosition)
    {
        int2 cellCoordinate = (int2)math.floor(
            unitPosition.Value * InverseCellSize
        );

        Cells.Add(cellCoordinate, entity);
    }
}
