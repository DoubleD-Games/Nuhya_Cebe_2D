
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitDetectionSystem))]
    public partial class UnitTargetSelectionSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<UnitCurrentTarget>();
            RequireForUpdate<UnitAttackTargetOrder>();
        }

        protected override void OnUpdate()
        {
            var job = new UnitTargetSelectionJob
            {
                DetectedTargetsLookup =
                    GetBufferLookup<UnitDetectedTarget>(true),

                UnitPositionLookup =
                    GetComponentLookup<UnitPosition>(true),

                UnitTeamLookup =
                    GetComponentLookup<UnitTeam>(true),

                UnitHealthLookup =
                    GetComponentLookup<UnitHealth>(true)
            };

            Dependency = job.ScheduleParallel(Dependency);
        }
    }
}
