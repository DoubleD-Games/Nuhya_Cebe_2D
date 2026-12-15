using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Независимо наводит башни на текущие цели юнитов.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitAttackSystem))]
    public partial struct UnitTurretRotationSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitTurretConfiguration>();
            state.RequireForUpdate<UnitTurretState>();
            state.RequireForUpdate<UnitCurrentTarget>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new UnitTurretRotationJob
            {
                PositionLookup = SystemAPI.GetComponentLookup<UnitPosition>(true),
                DeltaTime = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
        }
    }
}
