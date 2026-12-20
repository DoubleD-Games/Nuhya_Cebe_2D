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

        [ReadOnly]
        public ComponentLookup<UnitFormationMember> FormationMemberLookup;

        public void Execute(
            Entity entity,
            in UnitPosition unitPosition,
            in UnitCurrentTarget currentTarget,
            DynamicBuffer<UnitWeaponState> weapons,
            in UnitPlayerOrder playerOrder,
            ref UnitMovementIntent intent)
        {
            // При удержании позиции запрещаем преследование.
            if (playerOrder.OrderType == UnitPlayerOrderType.Hold)
            {
                intent.Direction = float2.zero;
                intent.Priority = UnitMovementIntent.PriorityHold;
                return;
            }

            // Участники формации не преследуют цели поодиночке.
            // Их движение определяется приказом группы и индивидуальным слотом.
            if (FormationMemberLookup.HasComponent(entity))
                return;

            Entity target = currentTarget.Value;

            // Если цель отсутствует, боевое поведение не предлагает движение.
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                intent.Direction = float2.zero;
                intent.Priority = UnitMovementIntent.PriorityNone;
                return;
            }

            // Не преследуем уничтоженную цель.
            if (HealthLookup[target].Current <= 0f)
            {
                intent.Direction = float2.zero;
                intent.Priority = UnitMovementIntent.PriorityNone;
                return;
            }

            float2 targetPosition = PositionLookup[target].Value;
            float2 direction = targetPosition - unitPosition.Value;
            float distanceSq = math.lengthsq(direction);
            float attackRange = 0f;
            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
                attackRange = math.max(attackRange, weapons[weaponIndex].Range);
            attackRange = math.max(0f, attackRange);

            // Если цель уже в радиусе стрельбы, остаёмся на месте.
            if (distanceSq <= attackRange * attackRange)
            {
                intent.Direction = float2.zero;
                intent.Priority = UnitMovementIntent.PriorityCombat;
                return;
            }

            // Иначе предлагаем движение к противнику.
            intent.Direction = math.normalizesafe(direction);
            intent.Priority = UnitMovementIntent.PriorityCombat;
        }
    }
}