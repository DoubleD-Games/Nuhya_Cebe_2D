using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    public partial struct UnitCombatSteeringSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitCurrentTarget>();
        }

        public void OnUpdate(ref SystemState state)
        {
            UnitCombatSteeringJob job = new UnitCombatSteeringJob
            {
                PositionLookup =
                    SystemAPI.GetComponentLookup<UnitPosition>(true),

                HealthLookup =
                    SystemAPI.GetComponentLookup<UnitHealth>(true),

                FormationMemberLookup =
                    SystemAPI.GetComponentLookup<UnitFormationMember>(true)
            };

            // Параллельно обновляем направление движения каждого юнита.
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}