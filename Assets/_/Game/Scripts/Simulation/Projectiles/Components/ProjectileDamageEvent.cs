using Unity.Entities;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Событие попадания снаряда по юниту.
    /// </summary>
    public struct ProjectileDamageEvent : IComponentData
    {
        public Entity Target;
        public float Damage;
        public int Team;
    }
}