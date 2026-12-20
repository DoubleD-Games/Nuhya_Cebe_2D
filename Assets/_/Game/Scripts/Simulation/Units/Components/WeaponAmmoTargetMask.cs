using System;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Категории целей, для которых может применяться вариант боеприпаса.
    /// </summary>
    [Flags]
    public enum WeaponAmmoTargetMask
    {
        None = 0,
        Infantry = 1 << 0,
        LightVehicle = 1 << 1,
        ArmoredVehicle = 1 << 2,
        Support = 1 << 3,
        All = Infantry | LightVehicle | ArmoredVehicle | Support
    }
}
