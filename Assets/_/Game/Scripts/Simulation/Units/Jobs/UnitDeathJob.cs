using Unity.Burst;
using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitDeathJob : IJobEntity
    {
        public EntityCommandBuffer.ParallelWriter CommandBuffer;

        public void Execute(
            Entity entity,
            [ChunkIndexInQuery] int sortKey,
            in UnitHealth health)
        {
            // Уничтожаем юнита, если его здоровье закончилось.
            if (health.Current <= 0f)
            {
                CommandBuffer.DestroyEntity(sortKey, entity);
            }
        }
    }
}