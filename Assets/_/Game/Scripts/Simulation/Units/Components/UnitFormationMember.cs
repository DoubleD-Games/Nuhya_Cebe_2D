using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Связывает юнита с группой и закрепляет за ним постоянный номер слота.
    /// </summary>
    public struct UnitFormationMember : IComponentData
    {
        public Entity Group;
        public int SlotIndex;
    }
}
