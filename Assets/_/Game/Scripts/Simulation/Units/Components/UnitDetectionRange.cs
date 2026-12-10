
using Unity.Entities;

/// <summary>
/// Радиус обнаружения других юнитов.
/// </summary>
public struct UnitDetectionRange : IComponentData
{
    /// <summary>
    /// Максимальное расстояние обнаружения в игровых единицах.
    /// </summary>
    public float Radius;
}
