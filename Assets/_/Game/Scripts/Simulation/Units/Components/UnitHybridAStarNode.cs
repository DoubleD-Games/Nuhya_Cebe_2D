using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Внутренний узел поиска Hybrid A*.
    /// </summary>
    internal struct UnitHybridAStarNode
    {
        public float2 Position;
        public float2 Heading;
        public int Gear;
        public float SteeringAngle;

        // Сторона уже начатого поворота: -1 вправо, 0 ещё не выбрана, +1 влево.
        public int TurnDirection;

        public int ParentIndex;
        public float Cost;
        public float EstimatedTotalCost;
    }
}