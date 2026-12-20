using UnityEngine;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Игровой профиль конкретной модели юнита. Не зависит от визуального идентификатора.
    /// </summary>
    [CreateAssetMenu(
        fileName = "UnitDefinition",
        menuName = "Modern Warfare RTS/Юниты/Игровой профиль юнита")]
    public sealed class UnitDefinition : ScriptableObject
    {
        [Header("Идентификация")]
        [SerializeField, Min(0)] private int definitionId;
        [SerializeField] private UnitRole role;
        [SerializeField, Min(-1)] private int visualProfileId = -1;
        [SerializeField] private UnitVehicleVisualProfile visualProfile;

        [Header("Живучесть")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        [Header("Обнаружение")]
        [SerializeField, Min(0f)] private float detectionRange = 5f;

        [Header("Передвижение")]
        [SerializeField] private UnitMovementType movementType = UnitMovementType.Tracked;
        [SerializeField, Min(0f)] private float maxForwardSpeed = 2f;
        [SerializeField, Min(0f)] private float maxReverseSpeed = 0.9f;
        [SerializeField, Min(0f)] private float acceleration = 1.4f;
        [SerializeField, Min(0f)] private float braking = 2.2f;
        [SerializeField, Min(0f)] private float maxTurnRateDegrees = 63f;
        [SerializeField, Min(0f)] private float minTurnRadius = 0.75f;
        [SerializeField, Min(0f)] private float wheelBase;
        [SerializeField, Range(0f, 89f)] private float maxSteeringAngleDegrees;
        [SerializeField] private bool canPivotTurn = true;

        [Header("Назначения вооружения")]
        [Tooltip("Боевые профили назначаются визуальным установкам по SlotId. Пустой список использует DefaultWeapon как резервное оружие.")]
        [SerializeField] private UnitWeaponAssignment[] weaponAssignments = System.Array.Empty<UnitWeaponAssignment>();

        [Header("Резервное вооружение")]
        [SerializeField] private WeaponDefinition defaultWeapon;

        public int DefinitionId => definitionId;
        public UnitRole Role => role;
        public int VisualProfileId => visualProfileId;
        public UnitVehicleVisualProfile VisualProfile => visualProfile;
        public float MaxHealth => maxHealth;
        public float DetectionRange => detectionRange;
        public UnitMovementType MovementType => movementType;
        public float MaxForwardSpeed => maxForwardSpeed;
        public float MaxReverseSpeed => maxReverseSpeed;
        public float Acceleration => acceleration;
        public float Braking => braking;
        public float MaxTurnRateDegrees => maxTurnRateDegrees;
        public float MinTurnRadius => minTurnRadius;
        public float WheelBase => wheelBase;
        public float MaxSteeringAngleDegrees => maxSteeringAngleDegrees;
        public bool CanPivotTurn => canPivotTurn;
        public UnitWeaponAssignment[] WeaponAssignments => weaponAssignments;
        public WeaponDefinition DefaultWeapon => defaultWeapon;

        private void OnValidate()
        {
            definitionId = Mathf.Max(0, definitionId);
            visualProfileId = Mathf.Max(-1, visualProfileId);
            maxHealth = Mathf.Max(1f, maxHealth);
            detectionRange = Mathf.Max(0f, detectionRange);
            maxForwardSpeed = Mathf.Max(0f, maxForwardSpeed);
            maxReverseSpeed = Mathf.Max(0f, maxReverseSpeed);
            acceleration = Mathf.Max(0f, acceleration);
            braking = Mathf.Max(0f, braking);
            maxTurnRateDegrees = Mathf.Max(0f, maxTurnRateDegrees);
            minTurnRadius = Mathf.Max(0f, minTurnRadius);
            wheelBase = Mathf.Max(0f, wheelBase);
            maxSteeringAngleDegrees = Mathf.Clamp(maxSteeringAngleDegrees, 0f, 89f);

            if (weaponAssignments == null)
                weaponAssignments = System.Array.Empty<UnitWeaponAssignment>();
        }
    }
}