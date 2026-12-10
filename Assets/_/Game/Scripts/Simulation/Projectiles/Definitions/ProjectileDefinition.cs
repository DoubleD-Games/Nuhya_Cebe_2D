using UnityEngine;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Настраиваемая конфигурация боеприпаса.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ProjectileDefinition",
        menuName = "Modern Warfare RTS/Projectile Definition"
    )]
    public class ProjectileDefinition : ScriptableObject
    {
        [Header("Основные характеристики")]

        public ProjectileType Type;

        [Min(0f)]
        public float Damage = 10f;

        [Min(0f)]
        public float Speed = 20f;

        [Min(0f)]
        public float MaxLifetime = 10f;

        [Min(0f)]
        public float MaxTravelDistance = 100f;

        [Header("Точность")]

        [Tooltip("Максимальный угол отклонения снаряда в градусах.")]
        [Range(0f, 45f)]
        public float SpreadAngleDegrees = 0f;

        [Header("Взрыв")]

        [Min(0f)]
        public float ExplosionRadius = 0f;

        [Min(0f)]
        public float FuseDelay = 0f;

        [Header("Баллистика")]

        [Tooltip("Множитель силы гравитации.")]
        [Min(0f)]
        public float GravityScale = 0f;
    }
}
