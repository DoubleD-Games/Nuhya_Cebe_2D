
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Событие детонации взрывного боеприпаса.
    /// </summary>
    public struct ProjectileExplosionEvent : IComponentData
    {
        public float2 Position;

        public float Damage;

        public float Radius;

        public int Team;
    }
}
