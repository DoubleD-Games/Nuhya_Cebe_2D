
using ModernWarfareRTS.Simulation.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

/// <summary>
/// Job для очистки пространственной сетки перед её перестроением.
/// </summary>
[BurstCompile]
[WithAll(typeof(UnitTag))]
public partial struct SpatialGridClearJob : IJobEntity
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
