using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Текущее состояние полёта и детонации снаряда.
    /// </summary>
    public struct ProjectileFlightState : IComponentData
    {
        public float ElapsedTime;
        public float TraveledDistance;

        // Текущая высота снаряда над игровой плоскостью.
        public float Height;

        // Текущая вертикальная скорость снаряда.
        public float VerticalVelocity;

        // Признак того, что снаряд уже попал в цель.
        public byte HasImpacted;

        // Оставшееся время до взрыва.
        public float FuseRemaining;
    }
}