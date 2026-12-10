
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitCombatSteeringJob : IJobEntity
    {
        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        public void Execute(
            in UnitPosition unitPosition,
            in UnitCurrentTarget currentTarget,
            in UnitWeaponStats weaponStats,
            in UnitPlayerOrder playerOrder,
            ref UnitMovement movement)
        {
            // При удержании позиции запрещаем преследование.
            if (playerOrder.OrderType == UnitPlayerOrderType.Hold)
            {
                movement.Direction = float2.zero;
                return;
            }

            Entity target = currentTarget.Value;

            // Если цель отсутствует, останавливаем юнита.
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                movement.Direction = float2.zero;
                return;
            }

            // Не преследуем уничтоженную цель.
            if (HealthLookup[target].Current <= 0f)
            {
                movement.Direction = float2.zero;
                return;
            }

            float2 targetPosition = PositionLookup[target].Value;

            float2 direction =
                targetPosition - unitPosition.Value;

            float distanceSq = math.lengthsq(direction);
            float attackRange = math.max(0f, weaponStats.Range);

            // Если цель уже в радиусе стрельбы, останавливаемся.
            if (distanceSq <= attackRange * attackRange)
            {
                movement.Direction = float2.zero;
                return;
            }

            // Иначе движемся к противнику.
            movement.Direction = math.normalizesafe(direction);
        }
    }
}
