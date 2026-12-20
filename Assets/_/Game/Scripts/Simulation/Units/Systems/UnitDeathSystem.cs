using Unity.Entities;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Simulation.Units
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(DamageApplySystem))]
    public partial struct UnitDeathSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<UnitHealth>();
        }

        public void OnUpdate(ref SystemState state)
        {
            // Получаем буфер команд уничтожения в конце симуляции.
            var ecbSingleton =
                SystemAPI.GetSingleton<
                    EndSimulationEntityCommandBufferSystem.Singleton
                >();

            var commandBuffer =
                ecbSingleton
                    .CreateCommandBuffer(state.WorldUnmanaged)
                    .AsParallelWriter();

            UnitDeathJob job = new UnitDeathJob
            {
                CommandBuffer = commandBuffer
            };

            // Проверяем здоровье всех юнитов параллельно.
            state.Dependency = job.ScheduleParallel(state.Dependency);
        }
    }
}