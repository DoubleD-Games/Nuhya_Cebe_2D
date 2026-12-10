
using ModernWarfareRTS.Simulation.Units;
using Unity.Entities;
using Unity.Jobs;

/// <summary>
/// Система обнаружения вражеских юнитов.
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(SpatialGridSystem))]
public partial class UnitDetectionSystem : SystemBase
{
    private EntityQuery _detectionQuery;

    /// <summary>
    /// Создаёт запрос юнитов, участвующих в обнаружении.
    /// </summary>
    protected override void OnCreate()
    {
        _detectionQuery = GetEntityQuery(
            ComponentType.ReadOnly<UnitTag>(),
            ComponentType.ReadOnly<UnitPosition>(),
            ComponentType.ReadOnly<UnitDetectionRange>(),
            ComponentType.ReadOnly<UnitTeam>(),
            ComponentType.ReadWrite<UnitDetectedTarget>()
        );

        RequireForUpdate(_detectionQuery);
    }

    /// <summary>
    /// Запускает параллельное обнаружение противников.
    /// </summary>
    protected override void OnUpdate()
    {
        SpatialGridSystem gridSystem =
            World.GetExistingSystemManaged<SpatialGridSystem>();

        if (gridSystem == null)
            return;

        // Получаем сетку и зависимость её построения.
        SpatialGridReadAccess grid =
            gridSystem.GetReadAccess(out JobHandle gridDependency);

        // Обновляем доступы к компонентам перед запуском Job.
        ComponentLookup<UnitPosition> positionLookup =
            GetComponentLookup<UnitPosition>(true);

        ComponentLookup<UnitTeam> teamLookup =
            GetComponentLookup<UnitTeam>(true);

        // Обнаружение должно начаться после построения Spatial Grid.
        JobHandle inputDependency = JobHandle.CombineDependencies(
            Dependency,
            gridDependency
        );

        JobHandle detectionHandle = new UnitDetectionJob
        {
            Cells = grid.Cells,
            PositionLookup = positionLookup,
            TeamLookup = teamLookup,
            InverseCellSize = grid.InverseCellSize
        }.ScheduleParallel(_detectionQuery, inputDependency);

        // Регистрируем Job как читателя пространственной сетки.
        gridSystem.RegisterReader(detectionHandle);

        Dependency = detectionHandle;
    }
}
