
using Unity.Entities;

/// <summary>
/// Элемент списка обнаруженных юнитом целей.
/// </summary>
public struct UnitDetectedTarget : IBufferElementData
{
    /// <summary>
    /// Сущность обнаруженной цели.
    /// </summary>
    public Entity Value;
}
