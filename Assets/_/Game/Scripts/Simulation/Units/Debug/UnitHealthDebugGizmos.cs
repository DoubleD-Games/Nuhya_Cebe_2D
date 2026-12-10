using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ModernWarfareRTS.Simulation.Units.Debug
{
    public sealed class UnitHealthDebugGizmos : MonoBehaviour
    {
        [Header("Настройки полосы здоровья")]

        [SerializeField]
        private float barWidth = 0.8f;

        [SerializeField]
        private float barHeight = 0.08f;

        [SerializeField]
        private float barOffset = 0.65f;

        private void OnDrawGizmos()
        {
            World world = World.DefaultGameObjectInjectionWorld;

            if (world == null || !world.IsCreated)
                return;

            EntityManager entityManager = world.EntityManager;

            EntityQuery query =
                entityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<UnitTag>(),
                    ComponentType.ReadOnly<UnitPosition>(),
                    ComponentType.ReadOnly<UnitHealth>()
                );

            NativeArray<Entity> entities =
                query.ToEntityArray(Allocator.Temp);

            Color previousColor = Gizmos.color;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPosition position =
                    entityManager.GetComponentData<UnitPosition>(entity);

                UnitHealth health =
                    entityManager.GetComponentData<UnitHealth>(entity);

                if (health.Max <= 0f || health.Current <= 0f)
                    continue;

                float healthPercent =
                    Mathf.Clamp01(health.Current / health.Max);

                Vector3 center = new Vector3(
                    position.Value.x,
                    position.Value.y + barOffset,
                    0f
                );

                // Рисуем фон полосы здоровья.
                Gizmos.color = new Color(0.35f, 0.05f, 0.05f);

                Gizmos.DrawCube(
                    center,
                    new Vector3(barWidth, barHeight, 0.02f)
                );

                // Рисуем оставшееся здоровье.
                Gizmos.color = Color.Lerp(
                    Color.red,
                    Color.green,
                    healthPercent
                );

                float currentWidth = barWidth * healthPercent;

                Vector3 healthCenter = center;

                healthCenter.x -=
                    (barWidth - currentWidth) * 0.5f;

                Gizmos.DrawCube(
                    healthCenter,
                    new Vector3(currentWidth, barHeight, 0.025f)
                );
            }

            entities.Dispose();
            query.Dispose();

            Gizmos.color = previousColor;
        }
    }
}