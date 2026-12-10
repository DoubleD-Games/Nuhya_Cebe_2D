using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Безопасное представление пространственной сетки только для чтения.
/// </summary>
public struct SpatialGridReadAccess
{
    /// <summary>
    /// Контейнер с сущностями, доступный только для чтения.
    /// </summary>
    public NativeParallelMultiHashMap<int2, Entity>.ReadOnly Cells;

    /// <summary>
    /// Размер одной ячейки в игровых единицах.
    /// </summary>
    public float CellSize;

    /// <summary>
    /// Обратный размер ячейки для ускорения вычислений.
    /// </summary>
    public float InverseCellSize;

    /// <summary>
    /// Создаёт представление сетки только для чтения.
    /// </summary>
    public SpatialGridReadAccess(
        NativeParallelMultiHashMap<int2, Entity>.ReadOnly cells,
        float cellSize,
        float inverseCellSize)
    {
        Cells = cells;
        CellSize = cellSize;
        InverseCellSize = inverseCellSize;
    }

    /// <summary>
    /// Вычисляет координаты ячейки для мировой позиции.
    /// </summary>
    public int2 GetCellCoordinate(float2 worldPosition)
    {
        return (int2)math.floor(worldPosition * InverseCellSize);
    }
}
