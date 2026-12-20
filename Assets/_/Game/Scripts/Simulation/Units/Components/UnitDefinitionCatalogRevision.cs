using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Версия ECS-каталога игровых профилей.
    /// Увеличивается при каждом обновлении данных из ScriptableObject.
    /// </summary>
    public struct UnitDefinitionCatalogRevision : IComponentData
    {
        public uint Value;
    }
}