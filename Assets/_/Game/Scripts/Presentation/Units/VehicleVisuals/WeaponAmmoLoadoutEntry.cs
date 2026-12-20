using System;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Загрузка конкретного типа боеприпаса в оружейную установку.
    /// Количество хранится в профиле оружия, а не в определении снаряда.
    /// </summary>
    [Serializable]
    public sealed class WeaponAmmoLoadoutEntry
    {
        [Tooltip("Тип боеприпаса, доступный этой установке.")]
        public WeaponAmmoDefinition Ammo;

        [Tooltip("Количество снарядов этого типа, загружаемых в орудие.")]
        [Min(0)]
        public int StartingRounds = 1;
    }
}
