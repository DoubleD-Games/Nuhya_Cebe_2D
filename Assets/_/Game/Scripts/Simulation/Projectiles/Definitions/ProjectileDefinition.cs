using UnityEngine;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Самостоятельный профиль боеприпаса, общий для разных установок и моделей техники.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ProjectileDefinition",
        menuName = "Modern Warfare RTS/Боеприпасы/Профиль боеприпаса"
    )]
    public sealed class ProjectileDefinition : ScriptableObject
    {
        [Header("Основные характеристики")]
        public ProjectileType Type;

        [Min(0.01f)]
        public float Speed = 20f;

        [Min(0f)]
        public float MaxLifetime = 10f;

        [Min(0f)]
        public float MaxTravelDistance = 100f;

        [Header("Точность")]
        [Tooltip("Максимальный угол отклонения снаряда в градусах.")]
        [Range(0f, 180f)]
        public float SpreadAngleDegrees;

        [Header("Попадание")]
        [Tooltip("Радиус проверки прямого попадания в игровом пространстве.")]
        [Min(0.01f)]
        public float HitRadius = 0.35f;

        public ProjectileImpactBehavior ImpactBehavior = ProjectileImpactBehavior.DirectDamage;

        [Tooltip("Если включено, взрывные боеприпасы детонируют в точке промаха.")]
        public bool DetonateOnMiss;

        [Header("Взрыв")]
        [Min(0f)]
        public float ExplosionRadius;

        [Min(0f)]
        public float FuseDelay;

        private void OnValidate()
        {
            Speed = Mathf.Max(0.01f, Speed);
            MaxLifetime = Mathf.Max(0f, MaxLifetime);
            MaxTravelDistance = Mathf.Max(0f, MaxTravelDistance);
            SpreadAngleDegrees = Mathf.Clamp(SpreadAngleDegrees, 0f, 180f);
            HitRadius = Mathf.Max(0.01f, HitRadius);
            ExplosionRadius = Mathf.Max(0f, ExplosionRadius);
            FuseDelay = Mathf.Max(0f, FuseDelay);

            if (ImpactBehavior != ProjectileImpactBehavior.DirectDamage &&
                ExplosionRadius <= 0f)
            {
                Debug.LogWarning(
                    $"Профиль боеприпаса «{name}»: для взрывного поведения нужен радиус взрыва больше нуля.",
                    this
                );
            }
        }
    }
}
