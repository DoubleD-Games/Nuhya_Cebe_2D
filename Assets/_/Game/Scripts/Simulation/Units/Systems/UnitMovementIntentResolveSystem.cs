using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Применяет намерение движения с учётом физической модели конкретного юнита.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitFormationSeparationSystem))]
    [UpdateBefore(typeof(UnitWeaponFireSystem))]
    public partial struct UnitMovementIntentResolveSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitMovementIntent>();
            state.RequireForUpdate<UnitMovementConfiguration>();
            state.RequireForUpdate<UnitMovementState>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new UnitMovementIntentResolveJob
            {
                DeltaTime = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
        }
    }
}
