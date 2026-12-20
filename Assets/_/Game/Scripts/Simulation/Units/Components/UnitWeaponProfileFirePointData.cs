using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Локальная точка вылета из запечённой конфигурации установки оружия.
    /// </summary>
    public struct UnitWeaponProfileFirePointData : IBufferElementData
    {
        public int DefinitionId;
        public int SlotId;
        public int PointId;
        public float2 LocalPosition;
    }
}
