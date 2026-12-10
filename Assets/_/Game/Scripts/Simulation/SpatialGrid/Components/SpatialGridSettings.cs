using Unity.Entities;

/// <summary>
/// Настройки пространственной сетки для поиска юнитов.
/// </summary>
public struct SpatialGridSettings : IComponentData
{
    /// <summary>
    /// Размер одной ячейки сетки в игровых единицах.
    /// </summary>
    public float CellSize;

    /// <summary>
    /// Максимальная вместимость сетки по количеству юнитов.
    /// </summary>
    public int Capacity;
}
