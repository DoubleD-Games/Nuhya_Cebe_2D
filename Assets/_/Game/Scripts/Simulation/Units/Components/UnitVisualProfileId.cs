using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Идентификатор визуального профиля конкретной модели юнита.
    /// Не является тактической ролью и не влияет на симуляцию.
    /// </summary>
    public struct UnitVisualProfileId : IComponentData
    {
        public int Value;
    }
}