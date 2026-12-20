using Unity.Entities;
using UnityEngine;

namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Преобразует каталог ScriptableObject в ECS DynamicBuffer.
    /// </summary>
    public class ProjectileDefinitionBaker :
        Baker<ProjectileDefinitionAuthoring>
    {
        public override void Bake(ProjectileDefinitionAuthoring authoring)
        {
            if (authoring.DefaultBullet == null ||
                authoring.TankShell == null ||
                authoring.ArtilleryShell == null ||
                authoring.Grenade == null)
            {
                Debug.LogError(
                    "Каталог боеприпасов заполнен не полностью: " +
                    authoring.name
                );

                return;
            }

            Entity entity = GetEntity(TransformUsageFlags.None);

            AddComponent(entity, new DefaultProjectileDefinitionTag());

            DynamicBuffer<ProjectileDefinitionData> definitions =
                AddBuffer<ProjectileDefinitionData>(entity);

            definitions.Add(CreateData(authoring.DefaultBullet));
            definitions.Add(CreateData(authoring.TankShell));
            definitions.Add(CreateData(authoring.ArtilleryShell));
            definitions.Add(CreateData(authoring.Grenade));
        }

        private static ProjectileDefinitionData CreateData(
            ProjectileDefinition definition)
        {
            return new ProjectileDefinitionData
            {
                Type = (int)definition.Type,

                Speed = definition.Speed,

                MaxLifetime = definition.MaxLifetime,
                MaxTravelDistance = definition.MaxTravelDistance,

                SpreadAngleDegrees = definition.SpreadAngleDegrees,

                ExplosionRadius = definition.ExplosionRadius,
                FuseDelay = definition.FuseDelay,
                ImpactBehavior = definition.ImpactBehavior,
                HitRadius = definition.HitRadius,
                DetonateOnMiss = (byte)(definition.DetonateOnMiss ? 1 : 0),

            };
        }
    }
}