
using Unity.Entities;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitWeaponFireSystem))]
    [UpdateBefore(typeof(DamageApplySystem))]
    [UpdateBefore(typeof(UnitDeathSystem))]
    public partial struct ProjectileMovementSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ProjectileTag>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var ecbSingleton =
                SystemAPI.GetSingleton<
                    EndSimulationEntityCommandBufferSystem.Singleton
                >();

            var commandBuffer =
                ecbSingleton
                    .CreateCommandBuffer(state.WorldUnmanaged)
                    .AsParallelWriter();

            ProjectileMovementJob job = new ProjectileMovementJob
            {
                UnitPositionLookup =
                    SystemAPI.GetComponentLookup<UnitPosition>(true),

                UnitTeamLookup =
                    SystemAPI.GetComponentLookup<UnitTeam>(true),

                UnitHealthLookup =
                    SystemAPI.GetComponentLookup<UnitHealth>(true),

                UnitMovementLookup =
                    SystemAPI.GetComponentLookup<UnitMovement>(true),

                CommandBuffer = commandBuffer,

                DeltaTime = SystemAPI.Time.DeltaTime
            };

            // Параллельная обработка снарядов.
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}
