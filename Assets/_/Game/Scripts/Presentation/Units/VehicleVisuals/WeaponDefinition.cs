using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Самостоятельный игровой профиль оружия, не зависящий от спрайта и места установки.
    /// </summary>
    [CreateAssetMenu(
        fileName = "WeaponDefinition",
        menuName = "Modern Warfare RTS/Вооружение/Профиль оружия")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [Header("Основные характеристики")]
        [SerializeField, Min(0f)] private float damage = 10f;
        [SerializeField, Min(0f)] private float minRange;
        [SerializeField, Min(0f)] private float range = 4f;
        [SerializeField, Min(0.01f)] private float reloadTime = 1f;

        [Header("Выбор целей")]
        [SerializeField] private WeaponTargetPriority targetPriority = WeaponTargetPriority.Nearest;
        [SerializeField] private bool requireStationary;

        [Header("Боеприпас")]
        [SerializeField, Min(0f)] private float projectileSpeed = 20f;
        [SerializeField] private ProjectileType projectileType = ProjectileType.Bullet;
        [SerializeField, Min(0f)] private float maxLifetime = 10f;
        [SerializeField, Min(0f)] private float maxTravelDistance = 40f;
        [SerializeField, Range(0f, 180f)] private float spreadAngleDegrees;
        [SerializeField, Min(0f)] private float explosionRadius;
        [SerializeField, Min(0f)] private float fuseDelay;
        [SerializeField] private float gravityScale;

        [Header("Стрельба очередями")]
        [SerializeField] private bool useBurstFire;
        [SerializeField, Min(2)] private int burstSizeMin = 2;
        [SerializeField, Range(2, 10)] private int burstSizeMax = 4;
        [SerializeField, Min(0.01f)] private float burstShotInterval = 0.12f;
        [SerializeField, Min(0f)] private float burstPauseMin = 0.8f;
        [SerializeField, Min(0f)] private float burstPauseMax = 1.5f;
        [SerializeField, Range(0f, 1f)] private float shortBurstPauseMaxFactor = 0.25f;

        public float Damage => damage;
        public float MinRange => minRange;
        public float Range => range;
        public float ReloadTime => reloadTime;
        public WeaponTargetPriority TargetPriority => targetPriority;
        public bool RequireStationary => requireStationary;
        public float ProjectileSpeed => projectileSpeed;
        public ProjectileType ProjectileType => projectileType;
        public float MaxLifetime => maxLifetime;
        public float MaxTravelDistance => maxTravelDistance;
        public float SpreadAngleDegrees => spreadAngleDegrees;
        public float ExplosionRadius => explosionRadius;
        public float FuseDelay => fuseDelay;
        public float GravityScale => gravityScale;
        public bool UseBurstFire => useBurstFire;
        public int BurstSizeMin => burstSizeMin;
        public int BurstSizeMax => burstSizeMax;
        public float BurstShotInterval => burstShotInterval;
        public float BurstPauseMin => burstPauseMin;
        public float BurstPauseMax => burstPauseMax;
        public float ShortBurstPauseMaxFactor => shortBurstPauseMaxFactor;

        private void OnValidate()
        {
            damage = Mathf.Max(0f, damage);
            range = Mathf.Max(0f, range);
            minRange = Mathf.Clamp(minRange, 0f, range);
            reloadTime = Mathf.Max(0.01f, reloadTime);
            projectileSpeed = Mathf.Max(0f, projectileSpeed);
            maxLifetime = Mathf.Max(0f, maxLifetime);
            maxTravelDistance = Mathf.Max(0f, maxTravelDistance);
            spreadAngleDegrees = Mathf.Clamp(spreadAngleDegrees, 0f, 180f);
            explosionRadius = Mathf.Max(0f, explosionRadius);
            fuseDelay = Mathf.Max(0f, fuseDelay);
            burstSizeMin = Mathf.Clamp(burstSizeMin, 2, 10);
            burstSizeMax = Mathf.Clamp(burstSizeMax, burstSizeMin, 10);
            burstShotInterval = Mathf.Max(0.01f, burstShotInterval);
            burstPauseMin = Mathf.Max(0f, burstPauseMin);
            burstPauseMax = Mathf.Max(burstPauseMin, burstPauseMax);
            shortBurstPauseMaxFactor = Mathf.Clamp01(shortBurstPauseMaxFactor);
        }
    }
}