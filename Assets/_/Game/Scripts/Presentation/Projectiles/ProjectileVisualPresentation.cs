using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

using ModernWarfareRTS.Simulation.Projectiles;

namespace ModernWarfareRTS.Presentation.Projectiles
{
    /// <summary>
    /// Отображает ECS-снаряды игровыми тактическими моделями через GPU instancing.
    /// </summary>
    public sealed class ProjectileVisualPresentation : MonoBehaviour
    {
        private const int PROJECTILE_TYPE_COUNT = 4;
        private const int MAX_INSTANCES_PER_TYPE = 4096;
        private const int MAX_BATCH_SIZE = 1023;
        private const float REFRESH_INTERVAL = 0.025f;
        private const float DRAW_Z = -0.01f;
        private const float HEIGHT_VISUAL_SCALE = 1f;

        private static readonly Color[] TYPE_COLORS =
        {
            new Color(1f, 0.88f, 0.42f, 1f),
            new Color(1f, 0.68f, 0.22f, 1f),
            new Color(1f, 0.34f, 0.12f, 1f),
            new Color(0.35f, 1f, 0.48f, 1f)
        };

        private static readonly Vector3[] TYPE_SCALES =
        {
            new Vector3(0.16f, 0.48f, 1f),
            new Vector3(0.22f, 0.72f, 1f),
            new Vector3(0.30f, 0.95f, 1f),
            new Vector3(0.30f, 0.30f, 1f)
        };

        private readonly Matrix4x4[][] _matrices =
            new Matrix4x4[PROJECTILE_TYPE_COUNT][];

        private readonly int[] _counts = new int[PROJECTILE_TYPE_COUNT];
        private readonly Matrix4x4[] _batchMatrices =
            new Matrix4x4[MAX_BATCH_SIZE];

        private readonly Mesh[] _typeMeshes = new Mesh[PROJECTILE_TYPE_COUNT];
        private readonly Material[] _typeMaterials =
            new Material[PROJECTILE_TYPE_COUNT];

        private EntityManager _entityManager;
        private EntityQuery _projectileQuery;
        private World _world;

        private bool _queryCreated;
        private bool _capacityWarningShown;
        private float _nextRefreshTime;

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError(
                    "Не найден активный ECS World для визуализации снарядов."
                );

                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;
            _projectileQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ProjectileTag>(),
                ComponentType.ReadOnly<ProjectilePosition>(),
                ComponentType.ReadOnly<ProjectileDirection>(),
                ComponentType.ReadOnly<ProjectileStats>(),
                ComponentType.ReadOnly<ProjectileFlightState>()
            );

            _queryCreated = true;

            for (int i = 0; i < PROJECTILE_TYPE_COUNT; i++)
            {
                _matrices[i] = new Matrix4x4[MAX_INSTANCES_PER_TYPE];
                _typeMeshes[i] = CreateProjectileMesh((ProjectileType)i);
                _typeMaterials[i] = CreateMaterial(
                    TYPE_COLORS[i],
                    "Материал снаряда " + (ProjectileType)i
                );
            }

            for (int i = 0; i < PROJECTILE_TYPE_COUNT; i++)
            {
                if (_typeMaterials[i] != null)
                    continue;

                UnityEngine.Debug.LogError(
                    "Не найден подходящий Unlit Shader для визуализации снарядов."
                );

                enabled = false;
                return;
            }

            UnityEngine.Debug.Log(
                "Игровая визуализация снарядов включена."
            );
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL;
                CollectInstances();
            }

            DrawInstances();
        }

        private void CollectInstances()
        {
            for (int i = 0; i < _counts.Length; i++)
                _counts[i] = 0;

            using NativeArray<Entity> entities =
                _projectileQuery.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                ProjectilePosition position =
                    _entityManager.GetComponentData<ProjectilePosition>(entity);

                ProjectileDirection direction =
                    _entityManager.GetComponentData<ProjectileDirection>(entity);

                ProjectileStats stats =
                    _entityManager.GetComponentData<ProjectileStats>(entity);

                ProjectileFlightState flightState =
                    _entityManager.GetComponentData<ProjectileFlightState>(entity);

                int type = math.clamp(
                    stats.Type,
                    0,
                    PROJECTILE_TYPE_COUNT - 1
                );

                int instanceIndex = _counts[type];

                if (instanceIndex >= MAX_INSTANCES_PER_TYPE)
                {
                    if (!_capacityWarningShown)
                    {
                        _capacityWarningShown = true;

                        UnityEngine.Debug.LogWarning(
                            "Достигнут лимит визуализации одного типа снарядов. " +
                            "Часть снарядов не будет отображена."
                        );
                    }

                    continue;
                }

                float2 forward = math.normalizesafe(
                    direction.Value,
                    new float2(0f, 1f)
                );

                float angle = math.degrees(
                    math.atan2(-forward.x, forward.y)
                );

                // Высота влияет только на отображение и не меняет координаты симуляции.
                Vector3 worldPosition = new Vector3(
                    position.Value.x,
                    position.Value.y +
                    flightState.Height * HEIGHT_VISUAL_SCALE,
                    DRAW_Z
                );

                Vector3 scale = TYPE_SCALES[type];

                // После попадания боеприпас с задержкой детонации становится заметнее.
                if (flightState.HasImpacted != 0)
                    scale *= 1.35f;

                _matrices[type][instanceIndex] = Matrix4x4.TRS(
                    worldPosition,
                    Quaternion.Euler(0f, 0f, angle),
                    scale
                );

                _counts[type]++;
            }
        }

        private void DrawInstances()
        {
            for (int type = 0; type < PROJECTILE_TYPE_COUNT; type++)
            {
                int totalCount = _counts[type];

                if (totalCount == 0 || _typeMeshes[type] == null)
                    continue;

                int offset = 0;

                while (offset < totalCount)
                {
                    int batchCount = math.min(
                        MAX_BATCH_SIZE,
                        totalCount - offset
                    );

                    System.Array.Copy(
                        _matrices[type],
                        offset,
                        _batchMatrices,
                        0,
                        batchCount
                    );

                    Graphics.DrawMeshInstanced(
                        _typeMeshes[type],
                        0,
                        _typeMaterials[type],
                        _batchMatrices,
                        batchCount,
                        null,
                        ShadowCastingMode.Off,
                        false,
                        gameObject.layer,
                        null,
                        LightProbeUsage.Off,
                        null
                    );

                    offset += batchCount;
                }
            }
        }

        private static Mesh CreateProjectileMesh(ProjectileType type)
        {
            Mesh mesh = new Mesh
            {
                name = "Модель снаряда " + type
            };

            switch (type)
            {
                case ProjectileType.Bullet:
                    SetPolygon(mesh,
                        new Vector2(-0.5f, -0.5f),
                        new Vector2(0f, -0.72f),
                        new Vector2(0.5f, -0.5f),
                        new Vector2(0.5f, 0.38f),
                        new Vector2(0f, 0.5f),
                        new Vector2(-0.5f, 0.38f));
                    break;

                case ProjectileType.TankShell:
                    SetPolygon(mesh,
                        new Vector2(-0.34f, -0.5f),
                        new Vector2(0.34f, -0.5f),
                        new Vector2(0.34f, 0.24f),
                        new Vector2(0f, 0.5f),
                        new Vector2(-0.34f, 0.24f));
                    break;

                case ProjectileType.ArtilleryShell:
                    SetPolygon(mesh,
                        new Vector2(-0.42f, -0.5f),
                        new Vector2(0.42f, -0.5f),
                        new Vector2(0.42f, 0.18f),
                        new Vector2(0.25f, 0.38f),
                        new Vector2(0f, 0.5f),
                        new Vector2(-0.25f, 0.38f),
                        new Vector2(-0.42f, 0.18f));
                    break;

                case ProjectileType.Grenade:
                    SetCircle(mesh, 0.5f, 16);
                    break;
            }

            return mesh;
        }

        private static void SetPolygon(Mesh mesh, params Vector2[] points)
        {
            Vector3[] vertices = new Vector3[points.Length];

            for (int i = 0; i < points.Length; i++)
                vertices[i] = new Vector3(points[i].x, points[i].y, 0f);

            int[] triangles = new int[(points.Length - 2) * 6];
            int index = 0;

            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles[index++] = 0;
                triangles[index++] = i;
                triangles[index++] = i + 1;

                triangles[index++] = 0;
                triangles[index++] = i + 1;
                triangles[index++] = i;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        private static void SetCircle(Mesh mesh, float radius, int segments)
        {
            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 6];

            vertices[0] = Vector3.zero;

            for (int i = 0; i < segments; i++)
            {
                float angle = math.PI * 2f * i / segments;
                vertices[i + 1] = new Vector3(
                    math.cos(angle) * radius,
                    math.sin(angle) * radius,
                    0f
                );
            }

            int index = 0;

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments + 1;

                triangles[index++] = 0;
                triangles[index++] = i + 1;
                triangles[index++] = next;

                triangles[index++] = 0;
                triangles[index++] = next;
                triangles[index++] = i + 1;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        private static Material CreateMaterial(Color color, string materialName)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader == null)
                shader = Shader.Find("Unlit/Color");

            if (shader == null)
                return null;

            Material material = new Material(shader)
            {
                name = materialName,
                color = color,
                enableInstancing = true
            };

            if (material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)CullMode.Off);

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            return material;
        }

        private void OnDestroy()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _projectileQuery.Dispose();
                _queryCreated = false;
            }

            for (int i = 0; i < PROJECTILE_TYPE_COUNT; i++)
            {
                if (_typeMeshes[i] != null)
                    Destroy(_typeMeshes[i]);

                if (_typeMaterials[i] != null)
                    Destroy(_typeMaterials[i]);
            }
        }
    }
}