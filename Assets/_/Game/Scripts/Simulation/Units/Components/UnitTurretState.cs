using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Состояние наведения башни в симуляции.
    /// Углы хранятся в радианах, отсчитываются от положительной оси X.
    /// </summary>
    public struct UnitTurretState : IComponentData
    {
        public float CurrentAngleRadians;
        public float DesiredAngleRadians;
        public float TurnSpeedRadiansPerSecond;
        public byte HasTarget;
    }
}
