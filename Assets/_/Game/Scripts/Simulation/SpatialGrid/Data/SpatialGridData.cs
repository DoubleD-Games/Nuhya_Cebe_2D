using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Данные пространственной сетки для быстрого поиска юнитов.
/// </summary>
public struct SpatialGridData : IDisposable
{
    /// <summary>
    /// Контейнер, связывающий координаты ячеек с сущностями юнитов.
    /// </summary>
    public NativeParallelMultiHashMap<int2, Entity> Cells;

    /// <summary>
    /// Размер одной ячейки в игровых единицах.
    /// </summary>
    public float CellSize;

    /// <summary>
    /// Обратное значение размера ячейки для ускорения вычислений.
    /// </summary>
    public float InverseCellSize;

    /// <summary>
    /// Проверяет, создан ли Native-контейнер.
    /// </summary>
    public bool IsCreated => Cells.IsCreated;

    /// <summary>
    /// Создаёт данные пространственной сетки.
    /// </summary>
    public SpatialGridData(int capacity, float cellSize, Allocator allocator)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Вместимость сетки должна быть больше нуля.");

        if (cellSize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Размер ячейки должен быть больше нуля.");

        Cells = new NativeParallelMultiHashMap<int2, Entity>(capacity, allocator);
        CellSize = cellSize;
        InverseCellSize = 1f / cellSize;
    }

    /// <summary>
    /// Вычисляет координаты ячейки для мировой позиции.
    /// </summary>
    public int2 GetCellCoordinate(float2 worldPosition)
    {
        return (int2)math.floor(worldPosition * InverseCellSize);
    }

    /// <summary>
    /// Удаляет все записи из сетки, не освобождая память.
    /// </summary>
    public void Clear()
    {
        if (Cells.IsCreated)
            Cells.Clear();
    }

    /// <summary>
    /// Освобождает память пространственной сетки.
    /// </summary>
    public void Dispose()
    {
        if (Cells.IsCreated)
            Cells.Dispose();
    }
}
