
using Unity.Entities;
using UnityEngine;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Преобразует конфигурацию боеприпаса в ECS-компонент.
    /// </summary>
    public class ProjectileDefinitionBaker :
        Baker<ProjectileDefinitionAuthoring>
    {
        public override void Bake(ProjectileDefinitionAuthoring authoring)
        {
            if (authoring.Definition == null)
            {
                Debug.LogWarning(
                    "Не назначена конфигурация боеприпаса: " +
                    authoring.name
                );

                return;
            }

            ProjectileDefinition definition =
                authoring.Definition;

            Entity entity = GetEntity(TransformUsageFlags.None);

            AddComponent(
                entity,
                new DefaultProjectileDefinitionTag()
            );

            AddComponent(
                entity,
                new ProjectileDefinitionData
                {
                    Type = (int)definition.Type,

                    Damage = definition.Damage,
                    Speed = definition.Speed,

                    MaxLifetime = definition.MaxLifetime,
                    MaxTravelDistance = definition.MaxTravelDistance,

                    SpreadAngleDegrees =
                        definition.SpreadAngleDegrees,

                    ExplosionRadius = definition.ExplosionRadius,
                    FuseDelay = definition.FuseDelay,

                    GravityScale = definition.GravityScale
                }
            );
        }
    }
}
