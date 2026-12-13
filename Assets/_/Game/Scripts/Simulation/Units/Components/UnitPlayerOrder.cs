
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит состояние выделения и приказ игрока.
    /// </summary>
    public struct UnitPlayerOrder : IComponentData
    {
        public float2 Destination;

        public UnitPlayerOrderType OrderType;

        public byte HasMoveOrder;
        public byte IsSelected;

        // Версия приказа для обнаружения новых запросов планировщиком.
        public uint OrderRevision;
    }
}
