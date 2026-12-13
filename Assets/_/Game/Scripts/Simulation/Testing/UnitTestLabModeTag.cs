using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Testing
{
    /// <summary>
    /// Маркер режима тестовой лаборатории. Отключает автоматическое создание стартовой армии.
    /// </summary>
    public struct UnitTestLabModeTag : IComponentData
    {
    }
}
