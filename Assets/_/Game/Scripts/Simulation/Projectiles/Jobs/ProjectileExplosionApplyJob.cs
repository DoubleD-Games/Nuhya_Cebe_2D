
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

using ModernWarfareRTS.Simulation.Units;

[BurstCompile]
public partial struct ProjectileExplosionApplyJob : IJobEntity
{
    [ReadOnly]
    public SpatialGridReadAccess Grid;

    [ReadOnly]
    public ComponentLookup<UnitPosition> UnitPositionLookup;

    [ReadOnly]
    public ComponentLookup<UnitTeam> UnitTeamLookup;

    // Записываем здоровье последовательно, без параллельных гонок.
    public ComponentLookup<UnitHealth> UnitHealthLookup;

    public EntityCommandBuffer.ParallelWriter CommandBuffer;

    public void Execute(
        Entity eventEntity,
        [ChunkIndexInQuery] int sortKey,
        in ModernWarfareRTS.Simulation.Projectiles.ProjectileExplosionEvent explosion)
    {
        float radius = math.max(0f, explosion.Radius);

        if (radius <= 0f)
        {
            CommandBuffer.DestroyEntity(sortKey, eventEntity);
            return;
        }

        float radiusSq = radius * radius;

        // Определяем диапазон ячеек, пересекающих радиус взрыва.
        int2 minCell = Grid.GetCellCoordinate(
            explosion.Position - new float2(radius, radius)
        );

        int2 maxCell = Grid.GetCellCoordinate(
            explosion.Position + new float2(radius, radius)
        );

        // Перебираем только подходящие ячейки.
        for (int x = minCell.x; x <= maxCell.x; x++)
        {
            for (int y = minCell.y; y <= maxCell.y; y++)
            {
                int2 cell = new int2(x, y);

                NativeParallelMultiHashMapIterator<int2> iterator;

                Entity unit;

                if (!Grid.Cells.TryGetFirstValue(
                    cell,
                    out unit,
                    out iterator))
                {
                    continue;
                }

                do
                {
                    // Проверяем наличие необходимых компонентов.
                    if (!UnitPositionLookup.HasComponent(unit) ||
                        !UnitTeamLookup.HasComponent(unit) ||
                        !UnitHealthLookup.HasComponent(unit))
                    {
                        continue;
                    }

                    // Не наносим урон союзникам.
                    if (UnitTeamLookup[unit].Value == explosion.Team)
                    {
                        continue;
                    }

                    UnitHealth health = UnitHealthLookup[unit];

                    // Не повреждаем уже уничтоженные юниты.
                    if (health.Current <= 0f)
                    {
                        continue;
                    }

                    float2 unitPosition =
                        UnitPositionLookup[unit].Value;

                    float distanceSq =
                        math.distancesq(
                            explosion.Position,
                            unitPosition
                        );

                    // Проверяем точное попадание в радиус.
                    if (distanceSq > radiusSq)
                    {
                        continue;
                    }

                    // Рассчитываем линейное затухание урона от центра к краю.
                    float distance = math.sqrt(distanceSq);

                    float damageMultiplier = math.saturate(
                        1f - distance / radius
                    );

                    float appliedDamage =
                        explosion.Damage * damageMultiplier;

                    if (appliedDamage <= 0f)
                    {
                        continue;
                    }

                    health.Current -= appliedDamage;

                    health.Current = math.max(
                        0f,
                        health.Current
                    );

                    UnitHealthLookup[unit] = health;

                }
                while (Grid.Cells.TryGetNextValue(
                    out unit,
                    ref iterator
                ));
            }
        }

        // Удаляем обработанное событие взрыва.
        CommandBuffer.DestroyEntity(sortKey, eventEntity);
    }
}
