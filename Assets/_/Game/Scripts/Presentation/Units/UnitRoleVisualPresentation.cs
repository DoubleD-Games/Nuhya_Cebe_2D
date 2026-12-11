using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Отображает роли ECS-юнитов плоскими тактическими силуэтами.
    /// Использует GPU instancing и не создаёт GameObject на каждого юнита.
    /// </summary>
    public sealed class UnitRoleVisualPresentation : MonoBehaviour
    {
        private const int ROLE_COUNT = 6;
        private const int TEAM_COUNT = 2;
        private const int MAX_INSTANCES_PER_GROUP = 4096;
        private const int MAX_BATCH_SIZE = 1023;
        private const float REFRESH_INTERVAL = 0.033f;
        private const float ICON_SCALE = 0.82f;
        private const float DRAW_Z = 0f;

        private static readonly string[] ROLE_NAMES =
        {
            "Танки",
            "Пехота",
            "БМП",
            "Разведка",
            "Огневая поддержка",
            "Поддержка"
        };

        private static readonly Color[] TEAM_COLORS =
        {
            new Color(0.16f, 0.62f, 1f, 1f),
            new Color(1f, 0.24f, 0.19f, 1f)
        };

        private readonly Matrix4x4[][] _matrices =
            new Matrix4x4[ROLE_COUNT * TEAM_COUNT][];

        private readonly int[] _counts = new int[ROLE_COUNT * TEAM_COUNT];
        private readonly Matrix4x4[] _batchMatrices =
            new Matrix4x4[MAX_BATCH_SIZE];
        private readonly Mesh[] _roleMeshes = new Mesh[ROLE_COUNT];
        private readonly Material[] _teamMaterials = new Material[TEAM_COUNT];

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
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
                    "Не найден активный ECS World для отображения юнитов."
                );
                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;
            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovement>(),
                ComponentType.ReadOnly<UnitTeam>(),
                ComponentType.ReadOnly<UnitRoleComponent>()
            );

            _queryCreated = true;

            for (int i = 0; i < _matrices.Length; i++)
                _matrices[i] = new Matrix4x4[MAX_INSTANCES_PER_GROUP];

            for (int role = 0; role < ROLE_COUNT; role++)
                _roleMeshes[role] = CreateRoleMesh((UnitRole)role);

            _teamMaterials[0] = CreateTeamMaterial(TEAM_COLORS[0]);
            _teamMaterials[1] = CreateTeamMaterial(TEAM_COLORS[1]);

            if (_teamMaterials[0] == null || _teamMaterials[1] == null)
            {
                UnityEngine.Debug.LogError(
                    "Не найден подходящий Unlit Shader для отображения юнитов."
                );
                enabled = false;
                return;
            }

            UnityEngine.Debug.Log(
                "Визуализация ролей юнитов включена. " +
                "Синие силуэты — своя команда, красные — противник."
            );
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            // ECS-позиции обновляем с ограниченной частотой, чтобы не перегружать CPU.
            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL;
                CollectInstances();
            }

            // Graphics.DrawMeshInstanced нужно вызывать каждый кадр:
            // команды отрисовки не сохраняются между кадрами.
            DrawInstances();
        }

        private void CollectInstances()
        {
            for (int i = 0; i < _counts.Length; i++)
                _counts[i] = 0;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitRoleComponent roleComponent =
                    _entityManager.GetComponentData<UnitRoleComponent>(entity);
                UnitTeam teamComponent =
                    _entityManager.GetComponentData<UnitTeam>(entity);
                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);
                UnitMovement movement =
                    _entityManager.GetComponentData<UnitMovement>(entity);

                int role = math.clamp((int)roleComponent.Value, 0, ROLE_COUNT - 1);
                int team = math.clamp(teamComponent.Value, 0, TEAM_COUNT - 1);
                int groupIndex = role * TEAM_COUNT + team;
                int instanceIndex = _counts[groupIndex];

                if (instanceIndex >= MAX_INSTANCES_PER_GROUP)
                {
                    if (!_capacityWarningShown)
                    {
                        _capacityWarningShown = true;
                        UnityEngine.Debug.LogWarning(
                            "Достигнут лимит визуализации одной роли и команды. " +
                            "Часть значков не будет отображена."
                        );
                    }

                    continue;
                }

                float2 direction = math.normalizesafe(
                    movement.Direction,
                    new float2(0f, 1f)
                );

                float angle = math.degrees(
                    math.atan2(-direction.x, direction.y)
                );

                Vector3 worldPosition = new Vector3(
                    position.Value.x,
                    position.Value.y,
                    DRAW_Z
                );

                Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
                Vector3 scale = Vector3.one * ICON_SCALE;

                _matrices[groupIndex][instanceIndex] =
                    Matrix4x4.TRS(worldPosition, rotation, scale);

                _counts[groupIndex]++;
            }
        }

        private void DrawInstances()
        {
            for (int role = 0; role < ROLE_COUNT; role++)
            {
                Mesh mesh = _roleMeshes[role];
                if (mesh == null)
                    continue;

                for (int team = 0; team < TEAM_COUNT; team++)
                {
                    int groupIndex = role * TEAM_COUNT + team;
                    int totalCount = _counts[groupIndex];

                    if (totalCount == 0)
                        continue;

                    int offset = 0;

                    while (offset < totalCount)
                    {
                        int batchCount = math.min(
                            MAX_BATCH_SIZE,
                            totalCount - offset
                        );

                        System.Array.Copy(
                            _matrices[groupIndex],
                            offset,
                            _batchMatrices,
                            0,
                            batchCount
                        );

                        Graphics.DrawMeshInstanced(
                            mesh,
                            0,
                            _teamMaterials[team],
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
        }

        private static Material CreateTeamMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            if (shader == null)
                shader = Shader.Find("Unlit/Color");

            if (shader == null)
                return null;

            Material material = new Material(shader);
            material.name = "Материал тактических значков";
            material.color = color;
            material.enableInstancing = true;

            // Не отбрасываем обратные грани тактических силуэтов.
            if (material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)CullMode.Off);

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            return material;
        }

        private static Mesh CreateRoleMesh(UnitRole role)
        {
            List<Vector3> vertices = new List<Vector3>(96);
            List<int> triangles = new List<int>(144);

            switch (role)
            {
                case UnitRole.Armor:
                    // Танк: широкий корпус, башня и длинный ствол.
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.25f, -0.42f),
                        new Vector2(0.25f, -0.42f),
                        new Vector2(0.31f, -0.25f),
                        new Vector2(0.31f, 0.30f),
                        new Vector2(0.20f, 0.46f),
                        new Vector2(-0.20f, 0.46f),
                        new Vector2(-0.31f, 0.30f),
                        new Vector2(-0.31f, -0.25f));
                    AddCircle(vertices, triangles, new Vector2(0f, 0.04f), 0.17f, 12);
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.045f, 0.05f),
                        new Vector2(0.045f, 0.05f),
                        new Vector2(0.045f, 0.62f),
                        new Vector2(-0.045f, 0.62f));
                    break;

                case UnitRole.Infantry:
                    // Пехота: три отдельных силуэта бойцов.
                    AddCircle(vertices, triangles, new Vector2(0f, 0.20f), 0.12f, 10);
                    AddCircle(vertices, triangles, new Vector2(-0.22f, -0.12f), 0.12f, 10);
                    AddCircle(vertices, triangles, new Vector2(0.22f, -0.12f), 0.12f, 10);
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.08f, 0.10f),
                        new Vector2(0.08f, 0.10f),
                        new Vector2(0.12f, 0.28f),
                        new Vector2(-0.12f, 0.28f));
                    break;

                case UnitRole.InfantryFightingVehicle:
                    // БМП: вытянутый корпус, компактная башня и короткий ствол.
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.22f, -0.48f),
                        new Vector2(0.22f, -0.48f),
                        new Vector2(0.30f, -0.30f),
                        new Vector2(0.30f, 0.34f),
                        new Vector2(0.18f, 0.48f),
                        new Vector2(-0.18f, 0.48f),
                        new Vector2(-0.30f, 0.34f),
                        new Vector2(-0.30f, -0.30f));
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.14f, -0.05f),
                        new Vector2(0.14f, -0.05f),
                        new Vector2(0.14f, 0.20f),
                        new Vector2(-0.14f, 0.20f));
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.035f, 0.10f),
                        new Vector2(0.035f, 0.10f),
                        new Vector2(0.035f, 0.43f),
                        new Vector2(-0.035f, 0.43f));
                    break;

                case UnitRole.Recon:
                    // Разведка: ромб с антенной.
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.30f, 0f),
                        new Vector2(0f, -0.48f),
                        new Vector2(0.30f, 0f),
                        new Vector2(0f, 0.48f));
                    AddCircle(vertices, triangles, new Vector2(0f, 0f), 0.11f, 10);
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.025f, 0.36f),
                        new Vector2(0.025f, 0.36f),
                        new Vector2(0.025f, 0.66f),
                        new Vector2(-0.025f, 0.66f));
                    break;

                case UnitRole.FireSupport:
                    // Огневая поддержка: основание и длинный артиллерийский ствол.
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.32f, -0.32f),
                        new Vector2(0.32f, -0.32f),
                        new Vector2(0.32f, 0.12f),
                        new Vector2(0.20f, 0.28f),
                        new Vector2(-0.20f, 0.28f),
                        new Vector2(-0.32f, 0.12f));
                    AddCircle(vertices, triangles, new Vector2(0f, 0.05f), 0.13f, 12);
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.045f, 0.08f),
                        new Vector2(0.045f, 0.08f),
                        new Vector2(0.045f, 0.70f),
                        new Vector2(-0.045f, 0.70f));
                    break;

                case UnitRole.Support:
                    // Поддержка: квадратная машина с медицинским/снабженческим крестом.
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.30f, -0.30f),
                        new Vector2(0.30f, -0.30f),
                        new Vector2(0.30f, 0.30f),
                        new Vector2(-0.30f, 0.30f));
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.055f, -0.22f),
                        new Vector2(0.055f, -0.22f),
                        new Vector2(0.055f, 0.22f),
                        new Vector2(-0.055f, 0.22f));
                    AddPolygon(vertices, triangles,
                        new Vector2(-0.22f, -0.055f),
                        new Vector2(0.22f, -0.055f),
                        new Vector2(0.22f, 0.055f),
                        new Vector2(-0.22f, 0.055f));
                    break;
            }

            // Добавляем обратную сторону каждого треугольника, чтобы силуэты
            // отображались независимо от направления камеры и отсечения граней.
            int frontFaceTriangleCount = triangles.Count;
            for (int i = 0; i < frontFaceTriangleCount; i += 3)
            {
                int first = triangles[i];
                int second = triangles[i + 1];
                int third = triangles[i + 2];

                triangles.Add(first);
                triangles.Add(third);
                triangles.Add(second);
            }

            Mesh mesh = new Mesh();
            mesh.name = "Тактический силуэт " + role;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddPolygon(
            List<Vector3> vertices,
            List<int> triangles,
            params Vector2[] points)
        {
            int start = vertices.Count;

            for (int i = 0; i < points.Length; i++)
                vertices.Add(new Vector3(points[i].x, points[i].y, 0f));

            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
            }
        }

        private static void AddCircle(
            List<Vector3> vertices,
            List<int> triangles,
            Vector2 center,
            float radius,
            int segments)
        {
            int start = vertices.Count;
            vertices.Add(new Vector3(center.x, center.y, 0f));

            for (int i = 0; i < segments; i++)
            {
                float angle = math.PI * 2f * i / segments;
                vertices.Add(new Vector3(
                    center.x + math.cos(angle) * radius,
                    center.y + math.sin(angle) * radius,
                    0f
                ));
            }

            for (int i = 0; i < segments; i++)
            {
                triangles.Add(start);
                triangles.Add(start + 1 + i);
                triangles.Add(start + 1 + ((i + 1) % segments));
            }
        }

        private void OnGUI()
        {
            if (!_queryCreated)
                return;

            GUILayout.BeginArea(
                new Rect(Screen.width - 225f, 12f, 213f, 174f),
                GUI.skin.box
            );

            GUILayout.Label("ОБОЗНАЧЕНИЯ ПОДРАЗДЕЛЕНИЙ");

            for (int i = 0; i < ROLE_NAMES.Length; i++)
                GUILayout.Label(GetRoleSymbol((UnitRole)i) + "  " + ROLE_NAMES[i]);

            GUILayout.Space(3f);
            GUILayout.Label("Синие — своя команда");
            GUILayout.Label("Красные — противник");

            GUILayout.EndArea();
        }

        private static string GetRoleSymbol(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Armor: return "▣";
                case UnitRole.Infantry: return "●";
                case UnitRole.InfantryFightingVehicle: return "▰";
                case UnitRole.Recon: return "◆";
                case UnitRole.FireSupport: return "▲";
                case UnitRole.Support: return "✚";
                default: return "•";
            }
        }

        private void OnDestroy()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _unitQuery.Dispose();
                _queryCreated = false;
            }

            for (int i = 0; i < _roleMeshes.Length; i++)
            {
                if (_roleMeshes[i] != null)
                    Destroy(_roleMeshes[i]);
            }

            for (int i = 0; i < _teamMaterials.Length; i++)
            {
                if (_teamMaterials[i] != null)
                    Destroy(_teamMaterials[i]);
            }
        }
    }
}