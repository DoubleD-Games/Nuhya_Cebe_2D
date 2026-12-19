using System;
using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Визуальная конфигурация одной оружейной установки техники.
    /// </summary>
    [Serializable]
    public sealed class UnitWeaponVisualDefinition
    {
        [Tooltip("Стабильный идентификатор установки, например main_cannon или roof_mg.")]
        public string SlotId = "weapon";

        [Tooltip("Необязательный спрайт отдельного оружия. Если не назначен, оружие считается частью спрайта корпуса или башни.")]
        public Sprite Sprite;

        [Tooltip("Если включено, установка крепится к Pivot башни. Иначе — к Pivot корпуса.")]
        public bool AttachToTurret = true;

        [Tooltip("Положение Pivot отдельного спрайта относительно Pivot родительской части. Для встроенного оружия не используется.")]
        public Vector2 MountOffset;

        [Tooltip("Угол отдельного спрайта относительно направления родительской части.")]
        public float RotationOffset;

        [Tooltip("Разрешает отдельному спрайту самостоятельно сопровождать текущую цель. Для встроенного оружия всегда выключено.")]
        public bool AimIndependently;

        [Tooltip("Скорость независимого поворота отдельного спрайта в градусах в секунду.")]
        [Min(0f)]
        public float TurnSpeed = 180f;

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
                AttachToTurret = true;
                AimIndependently = false;
                MountOffset = Vector2.zero;
                RotationOffset = 0f;
            }
        }
    }
}