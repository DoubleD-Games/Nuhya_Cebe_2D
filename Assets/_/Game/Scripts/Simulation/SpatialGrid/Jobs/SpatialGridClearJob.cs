using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

/// <summary>
/// Одноразовая задача очистки пространственной сетки перед её перестроением.
/// </summary>
[BurstCompile]
public struct SpatialGridClearJob : IJob
{
    /// <summary>
    /// Контейнер с записями пространственной сетки.
    /// </summary>
    public NativeParallelMultiHashMap<int2, Entity> Cells;

    /// <summary>
    /// Удаляет все записи, сохраняя выделенную память контейнера.
    /// </summary>
    public void Execute()
    {
        Cells.Clear();
    }
}
