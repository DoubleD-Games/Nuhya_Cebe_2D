using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Выбирает цель и совместимый с её классом боеприпас для каждой установки.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(UnitTag))]
    public partial struct UnitWeaponTargetSelectionJob : IJobEntity
    {
        [ReadOnly] public ComponentLookup<UnitPosition> PositionLookup;
        [ReadOnly] public ComponentLookup<UnitTeam> TeamLookup;
        [ReadOnly] public ComponentLookup<UnitHealth> HealthLookup;
        [ReadOnly] public ComponentLookup<UnitRoleComponent> RoleLookup;

        public void Execute(
            in UnitPosition unitPosition,
            in UnitTeam unitTeam,
            in UnitAttackTargetOrder attackOrder,
            DynamicBuffer<UnitDetectedTarget> detectedTargets,
            DynamicBuffer<UnitWeaponAmmoState> ammoStates,
            DynamicBuffer<UnitWeaponState> weapons)
        {
            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
            {
                UnitWeaponState weapon = weapons[weaponIndex];
                Entity selectedTarget = Entity.Null;
                int selectedAmmoIndex = -1;
                float bestDistanceSq = float.MaxValue;
                float minRange = math.clamp(weapon.MinRange, 0f, math.max(0f, weapon.Range));
                float minRangeSq = minRange * minRange;
                float range = math.max(0f, weapon.Range);
                float rangeSq = range * range;

                // Ручной приказ имеет приоритет, но для цели всё равно нужен совместимый боеприпас.
                if (attackOrder.HasTarget != 0 &&
                    IsValidEnemy(attackOrder.Target, unitTeam.Value) &&
                    TrySelectAmmo(attackOrder.Target, weapon, ammoStates, out int manualAmmoIndex))
                {
                    float distanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[attackOrder.Target].Value
                    );

                    if (distanceSq >= minRangeSq && distanceSq <= rangeSq)
                    {
                        selectedTarget = attackOrder.Target;
                        selectedAmmoIndex = manualAmmoIndex;
                        bestDistanceSq = distanceSq;
                    }
                }

                // Для режима ближайшей цели удерживаем текущую цель, пока она подходит оружию.
                if (selectedTarget == Entity.Null &&
                    weapon.TargetPriority == (int)WeaponTargetPriority.Nearest &&
                    range > 0f &&
                    IsValidEnemy(weapon.Target, unitTeam.Value) &&
                    TrySelectAmmo(weapon.Target, weapon, ammoStates, out int currentAmmoIndex))
                {
                    float currentDistanceSq = math.distancesq(
                        unitPosition.Value,
                        PositionLookup[weapon.Target].Value
                    );

                    if (currentDistanceSq >= minRangeSq && currentDistanceSq <= rangeSq)
                    {
                        selectedTarget = weapon.Target;
                        selectedAmmoIndex = currentAmmoIndex;
                        bestDistanceSq = currentDistanceSq;
                    }
                }

                if (selectedTarget == Entity.Null && range > 0f)
                {
                    for (int targetIndex = 0; targetIndex < detectedTargets.Length; targetIndex++)
                    {
                        Entity candidate = detectedTargets[targetIndex].Value;
                        if (!IsValidEnemy(candidate, unitTeam.Value) ||
                            !TrySelectAmmo(candidate, weapon, ammoStates, out int candidateAmmoIndex))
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
                            continue;

                        selectedTarget = candidate;
                        selectedAmmoIndex = candidateAmmoIndex;
                        bestDistanceSq = distanceSq;
                    }
                }

                weapon.Target = selectedTarget;
                weapon.SelectedAmmoIndex = selectedAmmoIndex;
                weapons[weaponIndex] = weapon;
            }
        }

        private bool TrySelectAmmo(
            Entity target,
            UnitWeaponState weapon,
            DynamicBuffer<UnitWeaponAmmoState> ammoStates,
            out int selectedIndex)
        {
            selectedIndex = -1;
            if (!RoleLookup.HasComponent(target))
                return false;

            WeaponAmmoTargetMask targetMask = GetTargetMask(RoleLookup[target].Value);
            int start = math.max(0, weapon.AmmoStartIndex);
            int end = math.min(ammoStates.Length, start + math.max(0, weapon.AmmoCount));

            // Ручной выбор имеет приоритет; несовместимый с целью снаряд не используется.
            if (weapon.ManualAmmoIndex >= 0)
            {
                int manualIndex = weapon.ManualAmmoIndex;
                if (manualIndex < start || manualIndex >= end)
                    return false;

                UnitWeaponAmmoState manualAmmo = ammoStates[manualIndex];
                if ((manualAmmo.TargetMask & targetMask) == 0)
                    return false;

                if (manualAmmo.RoundsRemaining != 0)
                {
                    selectedIndex = manualIndex;
                    return true;
                }

                // Если выбранный вручную тип закончился, автоматически ищем совместимую замену.
            }

            // Порядок в боекомплекте задаёт приоритет выбора при совпадении нескольких масок.
            for (int i = start; i < end; i++)
            {
                if (ammoStates[i].RoundsRemaining == 0 || (ammoStates[i].TargetMask & targetMask) == 0)
                    continue;

                selectedIndex = i;
                return true;
            }

            return false;
        }

        private static WeaponAmmoTargetMask GetTargetMask(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Infantry:
                    return WeaponAmmoTargetMask.Infantry;
                case UnitRole.Armor:
                    return WeaponAmmoTargetMask.ArmoredVehicle;
                case UnitRole.InfantryFightingVehicle:
                    return WeaponAmmoTargetMask.LightVehicle | WeaponAmmoTargetMask.ArmoredVehicle;
                case UnitRole.Recon:
                case UnitRole.FireSupport:
                    return WeaponAmmoTargetMask.LightVehicle;
                case UnitRole.Support:
                    return WeaponAmmoTargetMask.Support;
                default:
                    return WeaponAmmoTargetMask.All;
            }
        }

        private bool IsValidEnemy(Entity target, int ownTeam)
        {
            if (target == Entity.Null ||
                !PositionLookup.HasComponent(target) ||
                !TeamLookup.HasComponent(target) ||
                !HealthLookup.HasComponent(target))
                return false;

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
                return candidateHealth < currentHealth;

            if (priority == (int)WeaponTargetPriority.HighestHealth &&
                candidateHealth != currentHealth)
                return candidateHealth > currentHealth;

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
