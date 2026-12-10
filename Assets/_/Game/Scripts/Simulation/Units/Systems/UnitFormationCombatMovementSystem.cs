using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет тактическую точку движения атакующих формаций.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitFormationCombatTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitAttackSystem))]
    public partial struct UnitFormationCombatMovementSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitFormationCombatState>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            UnitFormationCombatMovementJob job =
                new UnitFormationCombatMovementJob
                {
                    MembersLookup =
                        SystemAPI.GetBufferLookup<UnitFormationMemberElement>(true),

                    PositionLookup =
                        SystemAPI.GetComponentLookup<UnitPosition>(true),

                    HealthLookup =
                        SystemAPI.GetComponentLookup<UnitHealth>(true),

                    PlayerOrderLookup =
                        SystemAPI.GetComponentLookup<UnitPlayerOrder>(true),

                    WeaponStatsLookup =
                        SystemAPI.GetComponentLookup<UnitWeaponStats>(true)
                };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
