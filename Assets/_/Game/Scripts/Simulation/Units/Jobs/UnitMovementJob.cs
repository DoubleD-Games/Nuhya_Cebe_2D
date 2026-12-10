using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    // Задача, которая обновляет положение всех юнитов.
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMovementJob : IJobEntity
    {
        public float DeltaTime;

        public void Execute(ref UnitPosition position, in UnitMovement movement)
        {
            position.Value += movement.Direction * movement.Speed * DeltaTime;
        }
    }
}