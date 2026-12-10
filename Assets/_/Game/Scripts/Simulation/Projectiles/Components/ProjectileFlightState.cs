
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

        // Признак того, что снаряд уже попал в цель.
        public byte HasImpacted;

        // Оставшееся время до взрыва.
        public float FuseRemaining;
    }
}
