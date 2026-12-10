
using Unity.Entities;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(ProjectileMovementSystem))]
    [UpdateAfter(typeof(ProjectileExplosionApplySystem))]
    [UpdateBefore(typeof(UnitDeathSystem))]
    public partial class DamageApplySystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<ProjectileDamageEvent>();
        }

        protected override void OnUpdate()
        {
            var ecbSingleton =
                SystemAPI.GetSingleton<
                    EndSimulationEntityCommandBufferSystem.Singleton
                >();

            var commandBuffer =
                ecbSingleton
                    .CreateCommandBuffer(World.Unmanaged)
                    .AsParallelWriter();

            DamageApplyJob job = new DamageApplyJob
            {
                UnitTeamLookup =
                    GetComponentLookup<UnitTeam>(true),

                UnitHealthLookup =
                    GetComponentLookup<UnitHealth>(false),

                CommandBuffer = commandBuffer
            };

            // Последовательное применение событий прямого урона.
            Dependency = job.Schedule(Dependency);
        }
    }
}
