using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Неизменяемые характеристики модели передвижения конкретного юнита.
    /// </summary>
    public struct UnitMovementConfiguration : IComponentData
    {
        public UnitMovementType Type;

        public float MaxForwardSpeed;
        public float MaxReverseSpeed;

        public float Acceleration;
        public float Braking;

        // Максимальная угловая скорость в радианах в секунду.
        public float MaxTurnRate;

        // Минимальный радиус поворота в игровых единицах.
        public float MinTurnRadius;

        // Колёсная база для кинематической велосипедной модели.
        public float WheelBase;

        // Максимальный угол поворота управляемых колёс в радианах.
        public float MaxSteeringAngle;

        // Разрешён ли разворот на месте.
        public byte CanPivotTurn;
    }
}
