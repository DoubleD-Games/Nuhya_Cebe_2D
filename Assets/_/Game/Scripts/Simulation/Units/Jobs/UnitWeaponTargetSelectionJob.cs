using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выбирает отдельную цель для каждой оружейной установки юнита.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitWeaponTargetSelectionJob : IJobEntity
    {
        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitTeam> TeamLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        public void Execute(
            in UnitPosition unitPosition,
            in UnitTeam unitTeam,
            in UnitAttackTargetOrder attackOrder,
            DynamicBuffer<UnitDetectedTarget> detectedTargets,
            DynamicBuffer<UnitWeaponState> weapons)
        {
            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
            {
                UnitWeaponState weapon = weapons[weaponIndex];
                Entity selectedTarget = Entity.Null;
                float bestDistanceSq = float.MaxValue;
                float range = math.max(0f, weapon.Range);
                float rangeSq = range * range;

                // Приказ игрока имеет приоритет, если цель жива и находится в дальности установки.
                if (attackOrder.HasTarget != 0 &&
                    IsValidEnemy(attackOrder.Target, unitTeam.Value))
                {
                    float manualDistanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[attackOrder.Target].Value
                    );

                    if (manualDistanceSq <= rangeSq)
                    {
                        selectedTarget = attackOrder.Target;
                        bestDistanceSq = manualDistanceSq;
                    }
                }

                // Если ручной приказ не применим, сохраняем текущую цель,
                // пока она остаётся живой и находится в дальности этого оружия.
                // Это предотвращает переключение между равноудалёнными целями каждый кадр.
                if (selectedTarget == Entity.Null &&
                    range > 0f &&
                    IsValidEnemy(weapon.Target, unitTeam.Value))
                {
                    float currentDistanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[weapon.Target].Value
                    );

                    if (currentDistanceSq <= rangeSq)
                    {
                        selectedTarget = weapon.Target;
                        bestDistanceSq = currentDistanceSq;
                    }
                }

                // Если текущая цель потеряна или вышла из дальности, выбираем ближайшую обнаруженную.
                if (selectedTarget == Entity.Null && range > 0f)
                {
                    for (int targetIndex = 0; targetIndex < detectedTargets.Length; targetIndex++)
                    {
                        Entity candidate = detectedTargets[targetIndex].Value;

                        if (!IsValidEnemy(candidate, unitTeam.Value))
                            continue;

                        float distanceSq = math.distancesq(
                            unitPosition.Value,
                            PositionLookup[candidate].Value
                        );

                        if (distanceSq > rangeSq)
                            continue;

                        bool isCloser = distanceSq < bestDistanceSq;
                        bool winsTie = distanceSq == bestDistanceSq &&
                            IsEntityBefore(candidate, selectedTarget);

                        if (!isCloser && !winsTie)
                            continue;

                        selectedTarget = candidate;
                        bestDistanceSq = distanceSq;
                    }
                }

                weapon.Target = selectedTarget;
                weapons[weaponIndex] = weapon;
            }
        }

        private bool IsValidEnemy(Entity target, int ownTeam)
        {
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !TeamLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
            {
                return false;
            }

            return TeamLookup[target].Value != ownTeam &&
                   HealthLookup[target].Current > 0f;
        }

        private static bool IsEntityBefore(Entity candidate, Entity current)
        {
            if (current == Entity.Null)
                return true;

            if (candidate.Index != current.Index)
                return candidate.Index < current.Index;

            return candidate.Version < current.Version;
        }
    }
}
