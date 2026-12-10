using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Хранит оставшееся время перезарядки оружия.
    /// </summary>
    public struct UnitWeaponCooldown : IComponentData
    {
        public float Remaining;
    }
}