using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Передаёт текущий waypoint в систему физического движения колёсной техники.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitWheeledPathPlannerSystem))]
    [UpdateAfter(typeof(UnitFormationSeparationSystem))]
    [UpdateBefore(typeof(UnitMovementIntentResolveSystem))]
    public partial struct UnitWheeledPathFollowerSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitMovementPlanState>();
            state.RequireForUpdate<UnitMovementWaypoint>();
            state.RequireForUpdate<UnitMovementIntent>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new UnitWheeledPathFollowerJob()
                .ScheduleParallel(state.Dependency);
        }
    }
}