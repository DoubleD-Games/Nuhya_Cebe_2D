using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Параметры движения и построения отдельной группы юнитов.
    /// Компонент размещается на отдельной ECS-сущности группы.
    /// </summary>
    public struct UnitFormationGroup : IComponentData
    {
        // Конечная точка назначения центра группы.
        public float2 Destination;

        // Текущий виртуальный центр группы.
        public float2 CurrentPosition;

        // Текущее направление фронта построения.
        public float2 Forward;

        public float Spacing;
        public int Columns;
        public int Rows;
        public int MemberCount;
        public UnitFormationType FormationType;
        public UnitFormationTacticalMode TacticalMode;

        // Единица, пока центр группы движется к конечной точке.
        public byte IsMoving;
    }
}
