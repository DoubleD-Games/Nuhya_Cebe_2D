using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет цели и выбирает совместимый боеприпас для каждой установки.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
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
                HealthLookup = SystemAPI.GetComponentLookup<UnitHealth>(true),
                RoleLookup = SystemAPI.GetComponentLookup<UnitRoleComponent>(true)
            };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
