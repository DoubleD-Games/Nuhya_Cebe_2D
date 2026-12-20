using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Обновляет тактическое сближение и поиск атакующих формаций.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitFormationCombatTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitWeaponFireSystem))]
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

                    WeaponStatesLookup =
                        SystemAPI.GetBufferLookup<UnitWeaponState>(true),

                    DetectionRangeLookup =
                        SystemAPI.GetComponentLookup<UnitDetectionRange>(true),

                    DeltaTime = SystemAPI.Time.DeltaTime
                };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
