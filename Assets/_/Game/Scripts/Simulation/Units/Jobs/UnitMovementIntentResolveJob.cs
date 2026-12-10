using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Применяет выбранное намерение как итоговое направление движения.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementIntentResolveJob : IJobEntity
    {
        public void Execute(
            in UnitMovementIntent intent,
            ref UnitMovement movement)
        {
            movement.Direction = intent.Direction;
        }
    }
}
