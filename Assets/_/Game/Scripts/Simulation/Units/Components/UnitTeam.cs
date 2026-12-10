
using Unity.Entities;

/// <summary>
/// Принадлежность юнита к определённой команде.
/// </summary>
public struct UnitTeam : IComponentData
{
    /// <summary>
    /// Идентификатор команды.
    /// Юниты с одинаковым идентификатором являются союзниками.
    /// </summary>
    public int Value;
}
