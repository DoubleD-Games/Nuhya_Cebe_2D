using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Настройки графического представления конкретной модели техники.
    /// Количество направлений определяется длиной массивов спрайтов.
    /// </summary>
    [CreateAssetMenu(
        fileName = "UnitVehicleVisualProfile",
        menuName = "Modern Warfare RTS/Визуализация/Профиль техники"
    )]
    public sealed class UnitVehicleVisualProfile : ScriptableObject
    {
        [Header("Спрайты корпуса")]
        [SerializeField] private Sprite[] bodyFrames = System.Array.Empty<Sprite>();
        [SerializeField] private float bodyFrameZeroAngle = 180f;
        [SerializeField] private bool bodyFramesClockwise = true;

        [Tooltip("Смещение точки Sprite Pivot корпуса относительно позиции ECS-юнита.")]
        [SerializeField] private Vector2 bodyPivotOffset;

        [Header("Точки крепления башни на корпусе")]
        [Tooltip("Точки относительно геометрического центра изображения корпуса. Индекс точки соответствует индексу кадра корпуса.")]
        [SerializeField] private Vector2[] bodyTurretMountOffsets = System.Array.Empty<Vector2>();

        [Header("Спрайты башни")]
        [SerializeField] private Sprite[] turretFrames = System.Array.Empty<Sprite>();
        [SerializeField] private float turretFrameZeroAngle = 180f;
        [SerializeField] private bool turretFramesClockwise = true;

        [Tooltip("Одна точка крепления башни относительно геометрического центра кадра 0. Для остальных кадров она поворачивается вместе с башней.")]
        [SerializeField] private Vector2 turretMountOffset;

        [Tooltip("Резерв для будущего независимого вращения башни. При совместном вращении с корпусом положение однозначно определяется точками соединения.")]
        [SerializeField] private Vector2 turretPivotOffset;

        [SerializeField, Min(0f)] private float turretTurnSpeed = 180f;

        public Sprite[] BodyFrames => bodyFrames;
        public Sprite[] TurretFrames => turretFrames;

        public float BodyFrameZeroAngle => bodyFrameZeroAngle;
        public bool BodyFramesClockwise => bodyFramesClockwise;
        public Vector2 BodyPivotOffset => bodyPivotOffset;

        public Vector2[] BodyTurretMountOffsets => bodyTurretMountOffsets;

        public float TurretFrameZeroAngle => turretFrameZeroAngle;
        public bool TurretFramesClockwise => turretFramesClockwise;
        public Vector2 TurretPivotOffset => turretPivotOffset;
        public Vector2 TurretMountOffset => turretMountOffset;
        public float TurretTurnSpeed => turretTurnSpeed;

        public bool HasBody => bodyFrames != null && bodyFrames.Length > 0;
        public bool HasTurret => turretFrames != null && turretFrames.Length > 0;

        /// <summary>
        /// Возвращает точку крепления корпуса для указанного кадра.
        /// Если профиль ещё не настроен, возвращается нулевое смещение.
        /// </summary>
        public Vector2 GetBodyTurretMountOffset(int frameIndex)
        {
            if (bodyTurretMountOffsets == null ||
                frameIndex < 0 ||
                frameIndex >= bodyTurretMountOffsets.Length)
                return Vector2.zero;

            return bodyTurretMountOffsets[frameIndex];
        }

#if UNITY_EDITOR
        public void SetBodyTurretMountOffset(int frameIndex, Vector2 value)
        {
            EnsureBodyTurretMountOffsets();

            if (frameIndex < 0 || frameIndex >= bodyTurretMountOffsets.Length)
                return;

            bodyTurretMountOffsets[frameIndex] = value;
        }

        public void SetTurretMountOffset(Vector2 value)
        {
            turretMountOffset = value;
        }
#endif

        private void OnValidate()
        {
            if (bodyFrames == null)
                bodyFrames = System.Array.Empty<Sprite>();

            if (turretFrames == null)
                turretFrames = System.Array.Empty<Sprite>();

            EnsureBodyTurretMountOffsets();
            turretTurnSpeed = Mathf.Max(0f, turretTurnSpeed);
        }

        private void EnsureBodyTurretMountOffsets()
        {
            int requiredLength = bodyFrames == null ? 0 : bodyFrames.Length;

            if (bodyTurretMountOffsets == null)
                bodyTurretMountOffsets = System.Array.Empty<Vector2>();

            if (bodyTurretMountOffsets.Length == requiredLength)
                return;

            System.Array.Resize(ref bodyTurretMountOffsets, requiredLength);
        }
    }
}