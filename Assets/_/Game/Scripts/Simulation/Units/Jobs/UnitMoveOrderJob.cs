
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitMoveOrderJob : IJobEntity
    {
        private const float ARRIVAL_DISTANCE = 0.5f;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        public void Execute(
            in UnitPosition position,
            in UnitCurrentTarget currentTarget,
            ref UnitPlayerOrder playerOrder,
            ref UnitMovement movement)
        {
            if (playerOrder.HasMoveOrder == 0)
                return;

            Entity target = currentTarget.Value;

            // Обычное движение и атака с продвижением уступают
            // приоритет боевому преследованию.
            if (playerOrder.OrderType != UnitPlayerOrderType.Retreat &&
                target != Entity.Null &&
                HealthLookup.HasComponent(target) &&
                HealthLookup[target].Current > 0f)
            {
                return;
            }

            float2 delta =
                playerOrder.Destination - position.Value;

            float distanceSq = math.lengthsq(delta);

            // Завершаем приказ при достижении точки назначения.
            if (distanceSq <= ARRIVAL_DISTANCE * ARRIVAL_DISTANCE)
            {
                movement.Direction = float2.zero;
                playerOrder.HasMoveOrder = 0;

                // После отхода юнит удерживает достигнутую позицию.
                if (playerOrder.OrderType == UnitPlayerOrderType.Retreat)
                {
                    playerOrder.OrderType = UnitPlayerOrderType.Hold;
                }

                return;
            }

            movement.Direction = math.normalizesafe(delta);
        }
    }
}
