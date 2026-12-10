using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет общую боевую цель атакующих формаций после обнаружения.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitAttackSystem))]
    public partial struct UnitFormationCombatTargetSelectionSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitFormationCombatState>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            UnitFormationCombatTargetSelectionJob job =
                new UnitFormationCombatTargetSelectionJob
                {
                    DetectedTargetsLookup =
                        SystemAPI.GetBufferLookup<UnitDetectedTarget>(true),

                    PositionLookup =
                        SystemAPI.GetComponentLookup<UnitPosition>(true),

                    TeamLookup =
                        SystemAPI.GetComponentLookup<UnitTeam>(true),

                    HealthLookup =
                        SystemAPI.GetComponentLookup<UnitHealth>(true),

                    PlayerOrderLookup =
                        SystemAPI.GetComponentLookup<UnitPlayerOrder>(true),

                    CurrentTargetLookup =
                        SystemAPI.GetComponentLookup<UnitCurrentTarget>(false)
                };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
