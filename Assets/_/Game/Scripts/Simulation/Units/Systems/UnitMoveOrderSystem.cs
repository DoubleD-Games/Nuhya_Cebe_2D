using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitCombatSteeringSystem))]
    public partial struct UnitMoveOrderSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitPlayerOrder>();
        }

        public void OnUpdate(ref SystemState state)
        {
            UnitMoveOrderJob job = new UnitMoveOrderJob
            {
                HealthLookup =
                    SystemAPI.GetComponentLookup<UnitHealth>(true),

                FormationMemberLookup =
                    SystemAPI.GetComponentLookup<UnitFormationMember>(true)
            };

            state.Dependency =
                job.ScheduleParallel(state.Dependency);
        }
    }
}