using System;
using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Один вариант боеприпаса, доступный оружейной установке.
    /// </summary>
    [Serializable]
    public sealed class WeaponAmmoDefinition
    {
        [Tooltip("Уникальное имя варианта боеприпаса внутри оружия.")]
        public string AmmoId = "default";

        [Tooltip("Начальный запас. -1 означает неограниченное количество.")]
        public int InitialRounds = -1;

        [Tooltip("Профиль полёта и воздействия боеприпаса.")]
        public ProjectileDefinition Projectile;

        [Tooltip("Классы целей, против которых разрешено применять этот боеприпас.")]
        public WeaponAmmoTargetMask TargetMask = WeaponAmmoTargetMask.All;

        [Tooltip("Урон этого боеприпаса. Значение -1 использует урон оружия.")]
        [Min(-1f)]
        public float Damage = -1f;
    }
}
