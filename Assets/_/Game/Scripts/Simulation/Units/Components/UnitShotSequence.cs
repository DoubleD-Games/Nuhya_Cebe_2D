using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Счётчик выстрелов юнита для воспроизводимого разброса.
    /// </summary>
    public struct UnitShotSequence : IComponentData
    {
        public uint Value;
    }
}