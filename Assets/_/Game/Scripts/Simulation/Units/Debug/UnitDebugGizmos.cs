
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ModernWarfareRTS.Simulation.Units
{
    public sealed class UnitDebugGizmos : MonoBehaviour
    {
        [SerializeField]
        private float markerSize = 0.2f;

        private void OnDrawGizmos()
        {
            World world =
                World.DefaultGameObjectInjectionWorld;

            if (world == null || !world.IsCreated)
                return;

            EntityManager entityManager =
                world.EntityManager;

            using EntityQuery query =
                entityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<UnitTag>(),
                    ComponentType.ReadOnly<UnitPosition>()
                );

            using NativeArray<UnitPosition> positions =
                query.ToComponentDataArray<UnitPosition>(
                    Allocator.Temp
                );

            Gizmos.color = Color.cyan;

            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 position = new Vector3(
                    positions[i].Value.x,
                    positions[i].Value.y,
                    0f
                );

                Gizmos.DrawCube(
                    position,
                    Vector3.one * markerSize
                );
            }
        }
    }
}
