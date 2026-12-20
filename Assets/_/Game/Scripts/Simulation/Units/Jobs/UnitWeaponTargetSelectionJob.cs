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
                float minRange = math.clamp(weapon.MinRange, 0f, math.max(0f, weapon.Range));
                float minRangeSq = minRange * minRange;
                float range = math.max(0f, weapon.Range);
                float rangeSq = range * range;

                // Ручной приказ игрока всегда имеет приоритет над автоматическим выбором.
                if (attackOrder.HasTarget != 0 &&
                    IsValidEnemy(attackOrder.Target, unitTeam.Value))
                {
                    float manualDistanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[attackOrder.Target].Value
                    );

                    if (manualDistanceSq >= minRangeSq && manualDistanceSq <= rangeSq)
                    {
                        selectedTarget = attackOrder.Target;
                        bestDistanceSq = manualDistanceSq;
                    }
                }

                // Для режима «ближайшая цель» сохраняем текущую цель,
                // пока она жива и остаётся в пределах дальности оружия.
                // Режимы по запасу здоровья каждый раз оценивают весь список обнаруженных целей.
                if (selectedTarget == Entity.Null &&
                    weapon.TargetPriority == (int)WeaponTargetPriority.Nearest &&
                    range > 0f &&
                    IsValidEnemy(weapon.Target, unitTeam.Value))
                {
                    float currentDistanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[weapon.Target].Value
                    );

                    if (currentDistanceSq >= minRangeSq && currentDistanceSq <= rangeSq)
                    {
                        selectedTarget = weapon.Target;
                        bestDistanceSq = currentDistanceSq;
                    }
                }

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

                        if (distanceSq < minRangeSq || distanceSq > rangeSq)
                            continue;

                        if (!IsBetterCandidate(
                            candidate,
                            selectedTarget,
                            distanceSq,
                            bestDistanceSq,
                            weapon.TargetPriority))
                        {
                            continue;
                        }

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

        private bool IsBetterCandidate(
            Entity candidate,
            Entity current,
            float candidateDistanceSq,
            float currentDistanceSq,
            int priority)
        {
            if (current == Entity.Null)
                return true;

            float candidateHealth = HealthLookup[candidate].Current;
            float currentHealth = HealthLookup[current].Current;

            if (priority == (int)WeaponTargetPriority.LowestHealth &&
                candidateHealth != currentHealth)
            {
                return candidateHealth < currentHealth;
            }

            if (priority == (int)WeaponTargetPriority.HighestHealth &&
                candidateHealth != currentHealth)
            {
                return candidateHealth > currentHealth;
            }

            if (candidateDistanceSq != currentDistanceSq)
                return candidateDistanceSq < currentDistanceSq;

            return IsEntityBefore(candidate, current);
        }

        private static bool IsEntityBefore(Entity candidate, Entity current)
        {
            if (candidate.Index != current.Index)
                return candidate.Index < current.Index;

            return candidate.Version < current.Version;
        }
    }
}
