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
        [SerializeField] private float bodyFrameZeroAngle;
        [SerializeField] private bool bodyFramesClockwise = true;
        [SerializeField] private Vector2 bodyPivotOffset;

        [Header("Спрайты башни")]
        [SerializeField] private Sprite[] turretFrames = System.Array.Empty<Sprite>();
        [SerializeField] private float turretFrameZeroAngle;
        [SerializeField] private bool turretFramesClockwise = true;
        [Tooltip("Точка на изображении башни, вокруг которой она вращается. Координаты относительно центра изображения башни: X — вправо, Y — вверх.")]
        [SerializeField] private Vector2 turretPivotOffset;
        [Tooltip("Точка крепления на изображении корпуса. Координаты относительно центра изображения корпуса: X — вправо, Y — вверх.")]
        [SerializeField] private Vector2 turretMountOffset;
        [SerializeField, Min(0f)] private float turretTurnSpeed = 180f;

        public Sprite[] BodyFrames => bodyFrames;
        public Sprite[] TurretFrames => turretFrames;

        public float BodyFrameZeroAngle => bodyFrameZeroAngle;
        public bool BodyFramesClockwise => bodyFramesClockwise;
        public Vector2 BodyPivotOffset => bodyPivotOffset;

        public float TurretFrameZeroAngle => turretFrameZeroAngle;
        public bool TurretFramesClockwise => turretFramesClockwise;
        public Vector2 TurretPivotOffset => turretPivotOffset;
        public Vector2 TurretMountOffset => turretMountOffset;
        public float TurretTurnSpeed => turretTurnSpeed;

        public bool HasBody => bodyFrames != null && bodyFrames.Length > 0;
        public bool HasTurret => turretFrames != null && turretFrames.Length > 0;

        private void OnValidate()
        {
            if (bodyFrames == null)
                bodyFrames = System.Array.Empty<Sprite>();

            if (turretFrames == null)
                turretFrames = System.Array.Empty<Sprite>();

            turretTurnSpeed = Mathf.Max(0f, turretTurnSpeed);
        }
    }
}