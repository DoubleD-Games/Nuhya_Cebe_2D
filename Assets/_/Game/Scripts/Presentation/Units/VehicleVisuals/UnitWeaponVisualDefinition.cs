using System;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Визуальная конфигурация установки: спрайт, крепление, наведение и точки вылета.
    /// Боевые характеристики находятся в отдельном WeaponDefinition.
    /// </summary>
    [Serializable]
    public sealed class UnitWeaponVisualDefinition
    {
        [Tooltip("Уникальный стабильный идентификатор установки в пределах профиля техники.")]
        public string SlotId = "weapon";

        [Tooltip("Необязательный отдельный спрайт оружия.")]
        public Sprite Sprite;

        [Tooltip("Если включено, установка крепится к Pivot башни. Иначе — к Pivot корпуса.")]
        public bool AttachToTurret = true;

        [Tooltip("Положение Pivot отдельного спрайта относительно родительской части.")]
        public Vector2 MountOffset;

        [Tooltip("Угол отдельного спрайта относительно направления родительской части.")]
        public float RotationOffset;

        [Tooltip("Разрешает отдельному спрайту самостоятельно сопровождать цель.")]
        public bool AimIndependently;

        [Tooltip("Скорость независимого поворота отдельного спрайта в градусах в секунду.")]
        [Min(0f)] public float TurnSpeed = 180f;

        [Header("Игровой профиль оружия")]
        [SerializeField] private WeaponDefinition weaponDefinition;
        public WeaponDefinition Weapon => weaponDefinition;

        [Header("Точки вылета")]
        [Tooltip("Одна или несколько точек вылета снарядов этой установки.")]
        public UnitWeaponFirePoint[] FirePoints = Array.Empty<UnitWeaponFirePoint>();

        public bool HasSeparateSprite => Sprite != null;

        public void Validate()
        {
            if (FirePoints == null)
                FirePoints = Array.Empty<UnitWeaponFirePoint>();

            TurnSpeed = Mathf.Max(0f, TurnSpeed);

            if (Sprite == null)
            {
                AimIndependently = false;
                MountOffset = Vector2.zero;
                RotationOffset = 0f;
            }
        }
    }
}