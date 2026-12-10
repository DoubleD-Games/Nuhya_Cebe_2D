using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Подготавливает намерения движения перед запуском систем поведения.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitCombatSteeringSystem))]
    public partial struct UnitMovementIntentResetSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitMovementIntent>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new UnitMovementIntentResetJob()
                .ScheduleParallel(state.Dependency);
        }
    }
}
