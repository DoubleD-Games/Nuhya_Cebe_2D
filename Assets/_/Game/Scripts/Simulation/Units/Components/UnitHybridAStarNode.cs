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
        public int ParentIndex;
        public float Cost;
        public float EstimatedTotalCost;
    }
}