using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет цели всех оружейных установок после обнаружения противников.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitAttackSystem))]
    public partial struct UnitWeaponTargetSelectionSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitWeaponState>();
            state.RequireForUpdate<UnitAttackTargetOrder>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            UnitWeaponTargetSelectionJob job = new UnitWeaponTargetSelectionJob
            {
                PositionLookup = SystemAPI.GetComponentLookup<UnitPosition>(true),
                TeamLookup = SystemAPI.GetComponentLookup<UnitTeam>(true),
                HealthLookup = SystemAPI.GetComponentLookup<UnitHealth>(true)
            };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
