using UnityEngine;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Связывает объект сцены с каталогом конфигураций боеприпасов.
    /// </summary>
    public class ProjectileDefinitionAuthoring : MonoBehaviour
    {
        [Header("Каталог боеприпасов")]
        public ProjectileDefinition DefaultBullet;
        public ProjectileDefinition TankShell;
        public ProjectileDefinition ArtilleryShell;
        public ProjectileDefinition Grenade;
    }
}