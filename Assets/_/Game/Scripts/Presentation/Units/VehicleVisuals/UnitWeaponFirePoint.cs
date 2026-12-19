using System;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Локальная точка вылета снаряда оружейной установки.
    /// </summary>
    [Serializable]
    public sealed class UnitWeaponFirePoint
    {
        [Tooltip("Имя точки для удобства настройки, например left_barrel или missile_02.")]
        public string PointId = "muzzle";

        [Tooltip("Локальная позиция точки вылета.")]
        public Vector2 LocalPosition;
    }
}