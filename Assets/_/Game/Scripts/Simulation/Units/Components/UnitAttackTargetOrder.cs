
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит вручную назначенную игроком цель для фокусировки огня.
    /// </summary>
    public struct UnitAttackTargetOrder : IComponentData
    {
        public Entity Target;
        public byte HasTarget;
    }
}
