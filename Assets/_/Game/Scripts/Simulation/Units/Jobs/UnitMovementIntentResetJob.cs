using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Сбрасывает намерения движения перед расчётом поведения юнитов.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementIntentResetJob : IJobEntity
    {
        public void Execute(ref UnitMovementIntent intent)
        {
            intent.Direction = float2.zero;
            intent.DesiredDistance = 0f;
            intent.Priority = UnitMovementIntent.PriorityNone;
        }
    }
}
