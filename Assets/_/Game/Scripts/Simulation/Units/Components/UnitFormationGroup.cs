using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Параметры приказа и построения отдельной группы юнитов.
    /// Компонент размещается на отдельной ECS-сущности группы.
    /// </summary>
    public struct UnitFormationGroup : IComponentData
    {
        public float2 Destination;
        public float2 Forward;
        public float Spacing;
        public int Columns;
        public int Rows;
        public int MemberCount;
        public UnitFormationType FormationType;
    }
}
