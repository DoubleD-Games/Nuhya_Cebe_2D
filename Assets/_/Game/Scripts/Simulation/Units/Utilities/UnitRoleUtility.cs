namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Правила размещения ролей внутри формации.
    /// </summary>
    public static class UnitRoleUtility
    {
        /// <summary>
        /// Возвращает приоритет размещения: меньшее значение ближе к фронту.
        /// </summary>
        public static int GetFormationPriority(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Armor: return 0;
                case UnitRole.InfantryFightingVehicle: return 1;
                case UnitRole.Infantry: return 2;
                case UnitRole.Recon: return 3;
                case UnitRole.FireSupport: return 4;
                case UnitRole.Support: return 5;
                default: return 6;
            }
        }
    }
}