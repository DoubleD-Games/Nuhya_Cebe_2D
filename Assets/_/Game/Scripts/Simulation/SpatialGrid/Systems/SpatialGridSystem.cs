
using ModernWarfareRTS.Simulation.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

/// <summary>
/// Система управления пространственной сеткой юнитов.
/// </summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(UnitMovementSystem))]
public partial class SpatialGridSystem : SystemBase
{
    private SpatialGridData _grid;

    private EntityQuery _settingsQuery;
    private EntityQuery _unitQuery;

    // Зависимости от Jobs других систем, читающих сетку.
    private JobHandle _readerDependency;

    /// <summary>
    /// Создаёт настройки и выделяет память для пространственной сетки.
    /// </summary>
    protected override void OnCreate()
    {
        _settingsQuery = GetEntityQuery(
            ComponentType.ReadOnly<SpatialGridSettings>()
        );

        _unitQuery = GetEntityQuery(
            ComponentType.ReadOnly<UnitTag>(),
            ComponentType.ReadOnly<UnitPosition>()
        );

        if (_settingsQuery.IsEmptyIgnoreFilter)
        {
            Entity settingsEntity = EntityManager.CreateEntity(
                typeof(SpatialGridSettings)
            );

            EntityManager.SetComponentData(
                settingsEntity,
                new SpatialGridSettings
                {
                    CellSize = 8f,
                    Capacity = 3000
                }
            );
        }

        SpatialGridSettings settings =
            _settingsQuery.GetSingleton<SpatialGridSettings>();

        _grid = new SpatialGridData(
            settings.Capacity,
            settings.CellSize,
            Allocator.Persistent
        );
    }

    /// <summary>
    /// Предоставляет другим системам доступ к сетке только для чтения.
    /// Возвращает зависимость, которую необходимо передать в Job.
    /// </summary>
    public SpatialGridReadAccess GetReadAccess(
        out JobHandle dependency)
    {
        dependency = Dependency;

        return new SpatialGridReadAccess(
            _grid.Cells.AsReadOnly(),
            _grid.CellSize,
            _grid.InverseCellSize
        );
    }

    /// <summary>
    /// Регистрирует Job другой системы, которая читает пространственную сетку.
    /// </summary>
    public void RegisterReader(JobHandle readerHandle)
    {
        _readerDependency = JobHandle.CombineDependencies(
            _readerDependency,
            readerHandle
        );
    }

    /// <summary>
    /// Очищает и заново заполняет пространственную сетку.
    /// </summary>
    protected override void OnUpdate()
    {
        // Перед перестроением ждём завершения всех читателей предыдущей сетки.
        Dependency = JobHandle.CombineDependencies(
            Dependency,
            _readerDependency
        );

        _readerDependency = default;

        int unitCount = _unitQuery.CalculateEntityCount();

        // Увеличиваем вместимость, если количество юнитов превысило текущую.
        if (unitCount > _grid.Cells.Capacity)
        {
            Dependency.Complete();

            _grid.Cells.Capacity = math.ceilpow2(unitCount);
        }

        // Очищаем предыдущие данные.
        Dependency = new SpatialGridClearJob
        {
            Cells = _grid.Cells
        }.Schedule(Dependency);

        // После очистки параллельно распределяем юнитов по ячейкам.
        Dependency = new SpatialGridBuildJob
        {
            Cells = _grid.Cells.AsParallelWriter(),
            InverseCellSize = _grid.InverseCellSize
        }.ScheduleParallel(Dependency);
    }

    /// <summary>
    /// Завершает все Jobs и освобождает память пространственной сетки.
    /// </summary>
    protected override void OnDestroy()
    {
        Dependency = JobHandle.CombineDependencies(
            Dependency,
            _readerDependency
        );

        Dependency.Complete();

        if (_grid.IsCreated)
        {
            _grid.Dispose();
        }
    }
}
