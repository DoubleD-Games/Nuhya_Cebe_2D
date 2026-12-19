using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace ModernWarfareRTS.Presentation.Units
{
    [CreateAssetMenu(fileName = "UnitVehicleVisualProfile", menuName = "Modern Warfare RTS/Визуализация/Профиль техники")]
    public sealed class UnitVehicleVisualProfile : ScriptableObject
    {
        [Header("Спрайты")]
        [SerializeField] private Sprite bodySprite;
        [SerializeField] private Sprite turretSprite;

        [Header("Ориентация спрайтов")]
        [Tooltip("Ноль означает, что перед корпуса направлен вверх (+Y).")]
        [FormerlySerializedAs("bodyFrameZeroAngle")]
        [SerializeField] private float bodyRotationOffset;
        [Tooltip("Ноль означает, что ствол башни направлен вверх (+Y).")]
        [FormerlySerializedAs("turretFrameZeroAngle")]
        [SerializeField] private float turretRotationOffset;

        [Header("Положение корпуса")]
        [Tooltip("Смещение Sprite Pivot корпуса относительно позиции ECS-юнита.")]
        [SerializeField] private Vector2 bodyPivotOffset;

        [Header("Крепление башни")]
        [Tooltip("Положение Pivot башни относительно геометрического центра корпуса.")]
        [SerializeField] private Vector2 bodyTurretMountOffset;

        [Header("Наведение")]
        [SerializeField, Min(0f)] private float turretTurnSpeed = 180f;

        [Header("Вооружение")]
        [Tooltip("Визуальные установки вооружения. Спрайт необязателен: пустое поле означает, что оружие уже нарисовано на корпусе или башне.")]
        [SerializeField] private UnitWeaponVisualDefinition[] weaponVisuals =
            Array.Empty<UnitWeaponVisualDefinition>();

        [SerializeField, HideInInspector, FormerlySerializedAs("bodyFrames")]
        private Sprite[] legacyBodyFrames = Array.Empty<Sprite>();
        [SerializeField, HideInInspector, FormerlySerializedAs("turretFrames")]
        private Sprite[] legacyTurretFrames = Array.Empty<Sprite>();
        [SerializeField, HideInInspector, FormerlySerializedAs("bodyTurretMountOffsets")]
        private Vector2[] legacyBodyTurretMountOffsets = Array.Empty<Vector2>();

        public Sprite BodySprite => bodySprite != null ? bodySprite : GetFirstSprite(legacyBodyFrames);
        public Sprite TurretSprite => turretSprite != null ? turretSprite : GetFirstSprite(legacyTurretFrames);
        public float BodyRotationOffset => bodyRotationOffset;
        public float TurretRotationOffset => turretRotationOffset;
        public Vector2 BodyPivotOffset => bodyPivotOffset;
        public Vector2 BodyTurretMountOffset => bodyTurretMountOffset;
        public float TurretTurnSpeed => turretTurnSpeed;
        public UnitWeaponVisualDefinition[] WeaponVisuals => weaponVisuals;
        public bool HasBody => BodySprite != null;
        public bool HasTurret => TurretSprite != null;

#if UNITY_EDITOR
        public void SetBodyTurretMountOffset(Vector2 value) => bodyTurretMountOffset = value;
#endif

        private void OnValidate()
        {
            if (bodySprite == null) bodySprite = GetFirstSprite(legacyBodyFrames);
            if (turretSprite == null) turretSprite = GetFirstSprite(legacyTurretFrames);

            if (legacyBodyTurretMountOffsets != null && legacyBodyTurretMountOffsets.Length > 0)
                bodyTurretMountOffset = legacyBodyTurretMountOffsets[0];

            legacyBodyFrames = Array.Empty<Sprite>();
            legacyTurretFrames = Array.Empty<Sprite>();
            legacyBodyTurretMountOffsets = Array.Empty<Vector2>();
            turretTurnSpeed = Mathf.Max(0f, turretTurnSpeed);

            if (weaponVisuals == null)
                weaponVisuals = Array.Empty<UnitWeaponVisualDefinition>();

            for (int i = 0; i < weaponVisuals.Length; i++)
                weaponVisuals[i]?.Validate();
        }

        private static Sprite GetFirstSprite(Sprite[] sprites)
        {
            if (sprites == null) return null;
            for (int i = 0; i < sprites.Length; i++)
                if (sprites[i] != null) return sprites[i];
            return null;
        }
    }
}