using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Ищет игровые профили по идентификатору или тактической роли.
    /// </summary>
    public static class UnitDefinitionCatalogUtility
    {
        public static bool TryGetById(
            DynamicBuffer<UnitDefinitionData> definitions,
            int definitionId,
            out UnitDefinitionData result)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                UnitDefinitionData definition = definitions[i];
                if (definition.DefinitionId != definitionId)
                    continue;

                result = definition;
                return true;
            }

            result = default;
            return false;
        }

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