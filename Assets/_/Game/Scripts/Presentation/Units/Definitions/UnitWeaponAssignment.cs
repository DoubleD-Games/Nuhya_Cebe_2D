using System;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Назначает боевой профиль конкретной визуальной оружейной установке по стабильному SlotId.
    /// </summary>
    [Serializable]
    public sealed class UnitWeaponAssignment
    {
        [Tooltip("SlotId установки из визуального профиля техники.")]
        public string SlotId = "weapon";

        [Tooltip("Боевые характеристики назначенного оружия.")]
        public WeaponDefinition Weapon;
    }
}