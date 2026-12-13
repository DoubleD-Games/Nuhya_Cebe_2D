using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Текущее физическое состояние движения конкретного юнита.
    /// </summary>
    public struct UnitMovementState : IComponentData
    {
        // Фактический курс корпуса в плоскости симуляции.
        public float2 Heading;

        // Текущая продольная скорость. Отрицательное значение означает задний ход.
        public float CurrentSpeed;

        // Фактическая угловая скорость в радианах в секунду.
        public float AngularVelocity;

        // Текущий угол поворота управляемых колёс в радианах.
        public float SteeringAngle;
    }
}
