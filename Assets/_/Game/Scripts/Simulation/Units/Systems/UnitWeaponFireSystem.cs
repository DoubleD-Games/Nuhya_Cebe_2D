using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выполняет стрельбу модульных оружейных установок после выбора их целей.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(UnitWeaponTargetSelectionSystem))]
    [UpdateBefore(typeof(UnitAttackSystem))]
    public partial struct UnitWeaponFireSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitWeaponState>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var ecbSingleton =
                SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();

            var commandBuffer = ecbSingleton
                .CreateCommandBuffer(state.WorldUnmanaged)
                .AsParallelWriter();

            UnitWeaponFireJob job = new UnitWeaponFireJob
            {
                PositionLookup = SystemAPI.GetComponentLookup<UnitPosition>(true),
                TeamLookup = SystemAPI.GetComponentLookup<UnitTeam>(true),
                HealthLookup = SystemAPI.GetComponentLookup<UnitHealth>(true),
                MovementLookup = SystemAPI.GetComponentLookup<UnitMovement>(true),
                CommandBuffer = commandBuffer,
                DeltaTime = SystemAPI.Time.DeltaTime
            };

            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}