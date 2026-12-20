using UnityEngine;
using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Профиль оружия: характеристики установки и список доступных боеприпасов.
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

        [Header("Боекомплект оружия")]
        [SerializeField, Min(1)] private int ammoCapacity = 60;
        [Tooltip("Состав загруженного боекомплекта. Количество каждого типа задаётся здесь, на уровне оружия.")]
        [SerializeField] private WeaponAmmoLoadoutEntry[] ammoLoadout = System.Array.Empty<WeaponAmmoLoadoutEntry>();
        [Tooltip("Совместимость со старыми профилями: один боеприпас для всех классов целей.")]
        [SerializeField] private ProjectileDefinition projectileDefinition;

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
        public int AmmoCapacity => ammoCapacity;
        public WeaponAmmoLoadoutEntry[] AmmoLoadout => ammoLoadout;
        public ProjectileDefinition ProjectileDefinition => projectileDefinition;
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
            ammoCapacity = Mathf.Max(1, ammoCapacity);
            range = Mathf.Max(0f, range);
            minRange = Mathf.Clamp(minRange, 0f, range);
            reloadTime = Mathf.Max(0.01f, reloadTime);
            burstSizeMin = Mathf.Clamp(burstSizeMin, 2, 10);
            burstSizeMax = Mathf.Clamp(burstSizeMax, burstSizeMin, 10);
            burstShotInterval = Mathf.Max(0.01f, burstShotInterval);
            burstPauseMin = Mathf.Max(0f, burstPauseMin);
            burstPauseMax = Mathf.Max(burstPauseMin, burstPauseMax);
            shortBurstPauseMaxFactor = Mathf.Clamp01(shortBurstPauseMaxFactor);
            if (ammoLoadout == null)
                ammoLoadout = System.Array.Empty<WeaponAmmoLoadoutEntry>();
        }
    }
}
