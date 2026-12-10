using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Элемент списка участников, который хранится на сущности формации.
    /// </summary>
    [InternalBufferCapacity(16)]
    public struct UnitFormationMemberElement : IBufferElementData
    {
        public Entity Value;
    }
}
