using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Поддерживает движение и поворот динамических формаций.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitMovementSystem))]
    [UpdateBefore(typeof(SpatialGridSystem))]
    public partial struct UnitFormationMovementSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitFormationGroup>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            UnitFormationMovementJob job = new UnitFormationMovementJob
            {
                MembersLookup =
                    SystemAPI.GetBufferLookup<UnitFormationMemberElement>(true),

                MovementLookup =
                    SystemAPI.GetComponentLookup<UnitMovement>(true),

                CombatStateLookup =
                    SystemAPI.GetComponentLookup<UnitFormationCombatState>(true),

                FormationMemberLookup =
                    SystemAPI.GetComponentLookup<UnitFormationMember>(true),

                PlayerOrderLookup =
                    SystemAPI.GetComponentLookup<UnitPlayerOrder>(false),

                DeltaTime = SystemAPI.Time.DeltaTime
            };

            state.Dependency =
                job.ScheduleParallel(state.Dependency);
        }
    }
}
