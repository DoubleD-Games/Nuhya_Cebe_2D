using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    [BurstCompile]
    public partial struct DamageApplyJob : IJobEntity
    {
        [ReadOnly]
        public ComponentLookup<UnitTeam> UnitTeamLookup;

        public ComponentLookup<UnitHealth> UnitHealthLookup;

        public EntityCommandBuffer.ParallelWriter CommandBuffer;

        public void Execute(
            Entity eventEntity,
            [ChunkIndexInQuery] int sortKey,
            in ProjectileDamageEvent damageEvent)
        {
            Entity target = damageEvent.Target;

            // Проверяем существование цели.
            if (target == Entity.Null ||
                !UnitTeamLookup.HasComponent(target) ||
                !UnitHealthLookup.HasComponent(target))
            {
                CommandBuffer.DestroyEntity(sortKey, eventEntity);
                return;
            }

            // Повторно проверяем команду цели.
            if (UnitTeamLookup[target].Value == damageEvent.Team)
            {
                CommandBuffer.DestroyEntity(sortKey, eventEntity);
                return;
            }

            UnitHealth health = UnitHealthLookup[target];

            // Не применяем урон к уже уничтоженной цели.
            if (health.Current > 0f)
            {
                health.Current -= damageEvent.Damage;

                if (health.Current < 0f)
                    health.Current = 0f;

                UnitHealthLookup[target] = health;
            }

            // Удаляем обработанное событие.
            CommandBuffer.DestroyEntity(sortKey, eventEntity);
        }
    }
}