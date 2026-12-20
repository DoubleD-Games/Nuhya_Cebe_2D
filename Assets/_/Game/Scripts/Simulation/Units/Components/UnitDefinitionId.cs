using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Идентификатор игрового профиля, по которому создан юнит.
    /// Не является тактической ролью или визуальным идентификатором.
    /// </summary>
    public struct UnitDefinitionId : IComponentData
    {
        public int Value;
    }
}
