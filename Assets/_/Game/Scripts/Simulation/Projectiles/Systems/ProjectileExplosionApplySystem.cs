
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

using ModernWarfareRTS.Simulation.Units;
using ModernWarfareRTS.Simulation.Projectiles;

[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(ProjectileMovementSystem))]
[UpdateBefore(typeof(DamageApplySystem))]
[UpdateBefore(typeof(UnitDeathSystem))]
public partial class ProjectileExplosionApplySystem : SystemBase
{
    protected override void OnCreate()
    {
        RequireForUpdate<
            ModernWarfareRTS.Simulation.Projectiles.ProjectileExplosionEvent
        >();
    }

    protected override void OnUpdate()
    {
        // Получаем систему пространственной сетки.
        SpatialGridSystem spatialGridSystem =
            World.GetExistingSystemManaged<SpatialGridSystem>();

        if (spatialGridSystem == null)
            return;

        // Получаем доступ к сетке и зависимость от её построения.
        SpatialGridReadAccess grid =
            spatialGridSystem.GetReadAccess(
                out JobHandle gridDependency
            );

        var ecbSingleton =
            SystemAPI.GetSingleton<
                EndSimulationEntityCommandBufferSystem.Singleton
            >();

        var commandBuffer =
            ecbSingleton
                .CreateCommandBuffer(World.Unmanaged)
                .AsParallelWriter();

        ProjectileExplosionApplyJob job =
            new ProjectileExplosionApplyJob
            {
                Grid = grid,

                UnitPositionLookup =
                    GetComponentLookup<UnitPosition>(true),

                UnitTeamLookup =
                    GetComponentLookup<UnitTeam>(true),

                UnitHealthLookup =
                    GetComponentLookup<UnitHealth>(false),

                CommandBuffer = commandBuffer
            };

        // Ждём завершения построения пространственной сетки.
        Dependency = JobHandle.CombineDependencies(
            Dependency,
            gridDependency
        );

        // Взрывы обрабатываются последовательно.
        Dependency = job.Schedule(Dependency);

        // Регистрируем читателя пространственной сетки.
        spatialGridSystem.RegisterReader(Dependency);
    }
}
