
using Unity.Entities;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Presentation.Debug
{
    /// <summary>
    /// Временно отображает ECS-снаряды с помощью Gizmos.
    /// </summary>
    public class ProjectileDebugGizmos : MonoBehaviour
    {
        private World _world;
        private EntityQuery _projectileQuery;
        private bool _queryCreated;

        private void OnEnable()
        {
            TryCreateQuery();
        }

        private void OnDisable()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _projectileQuery.Dispose();
            }

            _queryCreated = false;
            _world = null;
        }

        private void TryCreateQuery()
        {
            World currentWorld = World.DefaultGameObjectInjectionWorld;

            if (currentWorld == null || !currentWorld.IsCreated)
                return;

            if (_queryCreated && _world == currentWorld)
                return;

            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _projectileQuery.Dispose();
            }

            _world = currentWorld;

            _projectileQuery =
                _world.EntityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<ProjectileTag>(),
                    ComponentType.ReadOnly<ProjectilePosition>(),
                    ComponentType.ReadOnly<ProjectileDirection>()
                );

            _queryCreated = true;
        }

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying)
                return;

            TryCreateQuery();

            if (!_queryCreated || _world == null || !_world.IsCreated)
                return;

            NativeArray<Entity> projectiles =
                _projectileQuery.ToEntityArray(Allocator.Temp);

            try
            {
                Gizmos.color = Color.yellow;

                foreach (Entity entity in projectiles)
                {
                    ProjectilePosition projectilePosition =
                        _world.EntityManager.GetComponentData<ProjectilePosition>(
                            entity
                        );

                    ProjectileDirection projectileDirection =
                        _world.EntityManager.GetComponentData<ProjectileDirection>(
                            entity
                        );

                    float2 position = projectilePosition.Value;
                    float2 direction =
                        math.normalizesafe(projectileDirection.Value);

                    Vector3 worldPosition = new Vector3(
                        position.x,
                        position.y,
                        0f
                    );

                    Vector3 directionEnd = new Vector3(
                        position.x + direction.x * 0.8f,
                        position.y + direction.y * 0.8f,
                        0f
                    );

                    // Отображаем корпус снаряда.
                    Gizmos.DrawSphere(worldPosition, 0.16f);

                    // Отображаем направление полёта.
                    Gizmos.DrawLine(worldPosition, directionEnd);
                }
            }
            finally
            {
                projectiles.Dispose();
            }
        }
    }
}
