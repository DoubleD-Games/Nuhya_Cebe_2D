
using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitTargetSelectionSystem))]
    [UpdateAfter(typeof(UnitMoveOrderSystem))]
    public partial class UnitAttackSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<UnitWeaponStats>();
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

            UnitAttackJob job = new UnitAttackJob
            {
                PositionLookup =
                    GetComponentLookup<UnitPosition>(true),

                TeamLookup =
                    GetComponentLookup<UnitTeam>(true),

                HealthLookup =
                    GetComponentLookup<UnitHealth>(true),

                MovementLookup =
                    GetComponentLookup<UnitMovement>(true),

                CommandBuffer = commandBuffer,

                DeltaTime = SystemAPI.Time.DeltaTime
            };

            // Параллельное создание снарядов.
            Dependency = job.ScheduleParallel(Dependency);
        }
    }
}
