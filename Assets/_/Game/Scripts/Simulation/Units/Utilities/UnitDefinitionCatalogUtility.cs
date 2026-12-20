using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Ищет игровой профиль по тактической роли, если для роли назначен ровно один профиль.
    /// </summary>
    public static class UnitDefinitionCatalogUtility
    {
        public static bool TryGetUniqueByRole(
            DynamicBuffer<UnitDefinitionData> definitions,
            UnitRole role,
            out UnitDefinitionData result)
        {
            bool found = false;
            result = default;

            for (int i = 0; i < definitions.Length; i++)
            {
                UnitDefinitionData definition = definitions[i];
                if (definition.Role != role)
                    continue;

                if (found)
                {
                    result = default;
                    return false;
                }

                result = definition;
                found = true;
            }

            return found;
        }
    }
}
