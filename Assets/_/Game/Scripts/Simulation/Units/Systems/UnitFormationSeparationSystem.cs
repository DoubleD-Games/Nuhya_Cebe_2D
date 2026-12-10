using Unity.Burst;
using Unity.Entities;
using Unity.Jobs;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выполняет локальное избегание столкновений между союзными юнитами.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitMoveOrderSystem))]
    [UpdateBefore(typeof(UnitMovementIntentResolveSystem))]
    public partial class UnitFormationSeparationSystem : SystemBase
    {
        private EntityQuery _unitQuery;

        protected override void OnCreate()
        {
            _unitQuery = GetEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitTeam>(),
                ComponentType.ReadWrite<UnitMovementIntent>()
            );

            RequireForUpdate(_unitQuery);
        }

        [BurstCompile]
        protected override void OnUpdate()
        {
            SpatialGridSystem gridSystem =
                World.GetExistingSystemManaged<SpatialGridSystem>();

            if (gridSystem == null)
                return;

            SpatialGridReadAccess grid =
                gridSystem.GetReadAccess(out JobHandle gridDependency);

            JobHandle inputDependency = JobHandle.CombineDependencies(
                Dependency,
                gridDependency
            );

            UnitFormationSeparationJob job =
                new UnitFormationSeparationJob
                {
                    Cells = grid.Cells,

                    PositionLookup =
                        GetComponentLookup<UnitPosition>(true),

                    TeamLookup =
                        GetComponentLookup<UnitTeam>(true),

                    FormationMemberLookup =
                        GetComponentLookup<UnitFormationMember>(true),

                    InverseCellSize = grid.InverseCellSize
                };

            JobHandle separationHandle =
                job.ScheduleParallel(_unitQuery, inputDependency);

            // SpatialGrid не должен очищать сетку, пока Job избегания её читает.
            gridSystem.RegisterReader(separationHandle);

            Dependency = separationHandle;
        }
    }
}
