using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Роль конкретного юнита. Хранится в ECS и доступна симуляции.
    /// </summary>
    public struct UnitRoleComponent : IComponentData
    {
        public UnitRole Value;
    }
}