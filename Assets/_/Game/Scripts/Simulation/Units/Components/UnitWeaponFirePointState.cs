using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Локальная точка вылета, принадлежащая оружейной установке по SlotId.
    /// Для отдельного оружейного спрайта координата задаётся относительно его Pivot.
    /// Для встроенного оружия — относительно Pivot корпуса или башни.
    /// </summary>
    public struct UnitWeaponFirePointState : IBufferElementData
    {
        public int SlotId;
        public int PointId;
        public float2 LocalPosition;
    }
}
