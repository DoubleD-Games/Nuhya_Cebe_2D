using System;
using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Конфигурация одной оружейной установки техники: внешний вид, боевые параметры и точки вылета.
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

        [Header("Боевые характеристики")]
        [Min(0f)] public float Damage = 10f;
        [Min(0f)] public float Range = 4f;
        [Min(0.01f)] public float ReloadTime = 1f;
        [Min(0f)] public float ProjectileSpeed = 20f;
        public ProjectileType ProjectileType = ProjectileType.Bullet;
        [Min(0f)] public float MaxLifetime = 10f;
        [Min(0f)] public float MaxTravelDistance = 40f;
        [Range(0f, 180f)] public float SpreadAngleDegrees;
        [Min(0f)] public float ExplosionRadius;
        [Min(0f)] public float FuseDelay;
        public float GravityScale;

        [Header("Точки вылета")]
        [Tooltip("Одна или несколько точек вылета снарядов этой установки.")]
        public UnitWeaponFirePoint[] FirePoints = Array.Empty<UnitWeaponFirePoint>();

        public bool HasSeparateSprite => Sprite != null;

        public void Validate()
        {
            if (FirePoints == null)
                FirePoints = Array.Empty<UnitWeaponFirePoint>();

            TurnSpeed = Mathf.Max(0f, TurnSpeed);
            Damage = Mathf.Max(0f, Damage);
            Range = Mathf.Max(0f, Range);
            ReloadTime = Mathf.Max(0.01f, ReloadTime);
            ProjectileSpeed = Mathf.Max(0f, ProjectileSpeed);
            MaxLifetime = Mathf.Max(0f, MaxLifetime);
            MaxTravelDistance = Mathf.Max(0f, MaxTravelDistance);
            SpreadAngleDegrees = Mathf.Clamp(SpreadAngleDegrees, 0f, 180f);
            ExplosionRadius = Mathf.Max(0f, ExplosionRadius);
            FuseDelay = Mathf.Max(0f, FuseDelay);

            if (Sprite == null)
            {
                AimIndependently = false;
                MountOffset = Vector2.zero;
                RotationOffset = 0f;
            }
        }
    }
}