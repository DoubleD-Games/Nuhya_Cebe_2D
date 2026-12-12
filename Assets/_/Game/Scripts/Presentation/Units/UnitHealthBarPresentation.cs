using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Отображает полосы здоровья повреждённых и выделенных ECS-юнитов.
    /// </summary>
    public sealed class UnitHealthBarPresentation : MonoBehaviour
    {
        private const float REFRESH_INTERVAL = 0.05f;
        private const float BAR_WIDTH = 0.8f;
        private const float BAR_HEIGHT = 0.08f;
        private const float BAR_OFFSET = 0.65f;
        private const float DRAW_Z = -0.02f;
        private const int MAX_INSTANCES = 4096;
        private const int MAX_BATCH_SIZE = 1023;

        private static readonly Color BACKGROUND_COLOR =
            new Color(0.12f, 0.035f, 0.035f, 0.95f);

        private static readonly Color GREEN_COLOR =
            new Color(0.18f, 0.88f, 0.28f, 1f);

        private static readonly Color YELLOW_COLOR =
            new Color(1f, 0.78f, 0.12f, 1f);

        private static readonly Color RED_COLOR =
            new Color(0.95f, 0.16f, 0.12f, 1f);

        private readonly Matrix4x4[] _backgroundMatrices =
            new Matrix4x4[MAX_INSTANCES];

        private readonly Matrix4x4[] _greenMatrices =
            new Matrix4x4[MAX_INSTANCES];

        private readonly Matrix4x4[] _yellowMatrices =
            new Matrix4x4[MAX_INSTANCES];

        private readonly Matrix4x4[] _redMatrices =
            new Matrix4x4[MAX_INSTANCES];

        private readonly Matrix4x4[] _batchMatrices =
            new Matrix4x4[MAX_BATCH_SIZE];

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private World _world;

        private Mesh _barMesh;
        private Material _backgroundMaterial;
        private Material _greenMaterial;
        private Material _yellowMaterial;
        private Material _redMaterial;

        private int _backgroundCount;
        private int _greenCount;
        private int _yellowCount;
        private int _redCount;

        private bool _queryCreated;
        private bool _capacityWarningShown;
        private float _nextRefreshTime;

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError(
                    "Не найден активный ECS World для полос здоровья."
                );

                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;

            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitHealth>(),
                ComponentType.ReadOnly<UnitPlayerOrder>()
            );

            _queryCreated = true;

            _barMesh = CreateBarMesh();

            _backgroundMaterial = CreateMaterial(
                BACKGROUND_COLOR,
                "Фон полосы здоровья"
            );

            _greenMaterial = CreateMaterial(
                GREEN_COLOR,
                "Зелёная полоса здоровья"
            );

            _yellowMaterial = CreateMaterial(
                YELLOW_COLOR,
                "Жёлтая полоса здоровья"
            );

            _redMaterial = CreateMaterial(
                RED_COLOR,
                "Красная полоса здоровья"
            );

            if (_backgroundMaterial == null ||
                _greenMaterial == null ||
                _yellowMaterial == null ||
                _redMaterial == null)
            {
                UnityEngine.Debug.LogError(
                    "Не найден подходящий Unlit Shader для полос здоровья."
                );

                enabled = false;
                return;
            }

            UnityEngine.Debug.Log(
                "Игровые полосы здоровья включены."
            );
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL;
                CollectHealthBars();
            }

            DrawHealthBars();
        }

        private void CollectHealthBars()
        {
            _backgroundCount = 0;
            _greenCount = 0;
            _yellowCount = 0;
            _redCount = 0;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitHealth health =
                    _entityManager.GetComponentData<UnitHealth>(entity);

                if (health.Max <= 0f || health.Current <= 0f)
                    continue;

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                float healthPercent =
                    math.saturate(health.Current / health.Max);

                // Полные полосы показываем только у выделенных юнитов.
                if (healthPercent >= 0.999f && order.IsSelected == 0)
                    continue;

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                if (_backgroundCount >= MAX_INSTANCES)
                {
                    if (!_capacityWarningShown)
                    {
                        _capacityWarningShown = true;

                        UnityEngine.Debug.LogWarning(
                            "Достигнут лимит полос здоровья. " +
                            "Часть индикаторов не будет отображена."
                        );
                    }

                    continue;
                }

                Vector3 center = new Vector3(
                    position.Value.x,
                    position.Value.y + BAR_OFFSET,
                    DRAW_Z
                );

                _backgroundMatrices[_backgroundCount] =
                    Matrix4x4.TRS(
                        center,
                        Quaternion.identity,
                        new Vector3(BAR_WIDTH, BAR_HEIGHT, 1f)
                    );

                _backgroundCount++;

                float fillWidth = BAR_WIDTH * healthPercent;

                Vector3 fillCenter = center;
                fillCenter.x -= (BAR_WIDTH - fillWidth) * 0.5f;

                Matrix4x4 fillMatrix = Matrix4x4.TRS(
                    fillCenter,
                    Quaternion.identity,
                    new Vector3(fillWidth, BAR_HEIGHT, 1f)
                );

                if (healthPercent > 0.6f)
                {
                    _greenMatrices[_greenCount] = fillMatrix;
                    _greenCount++;
                }
                else if (healthPercent > 0.3f)
                {
                    _yellowMatrices[_yellowCount] = fillMatrix;
                    _yellowCount++;
                }
                else
                {
                    _redMatrices[_redCount] = fillMatrix;
                    _redCount++;
                }
            }
        }

        private void DrawHealthBars()
        {
            DrawInstances(
                _backgroundMatrices,
                _backgroundCount,
                _backgroundMaterial
            );

            DrawInstances(
                _greenMatrices,
                _greenCount,
                _greenMaterial
            );

            DrawInstances(
                _yellowMatrices,
                _yellowCount,
                _yellowMaterial
            );

            DrawInstances(
                _redMatrices,
                _redCount,
                _redMaterial
            );
        }

        private void DrawInstances(
            Matrix4x4[] matrices,
            int totalCount,
            Material material)
        {
            if (totalCount == 0 || _barMesh == null || material == null)
                return;

            int offset = 0;

            while (offset < totalCount)
            {
                int batchCount = math.min(
                    MAX_BATCH_SIZE,
                    totalCount - offset
                );

                System.Array.Copy(
                    matrices,
                    offset,
                    _batchMatrices,
                    0,
                    batchCount
                );

                Graphics.DrawMeshInstanced(
                    _barMesh,
                    0,
                    material,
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

        private static Mesh CreateBarMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "Геометрия полосы здоровья"
            };

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f)
            };

            mesh.triangles = new[]
            {
                0, 1, 2,
                0, 2, 3
            };

            mesh.RecalculateBounds();
            return mesh;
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

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            return material;
        }

        private void OnDestroy()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _unitQuery.Dispose();
                _queryCreated = false;
            }

            if (_barMesh != null)
                Destroy(_barMesh);

            if (_backgroundMaterial != null)
                Destroy(_backgroundMaterial);

            if (_greenMaterial != null)
                Destroy(_greenMaterial);

            if (_yellowMaterial != null)
                Destroy(_yellowMaterial);

            if (_redMaterial != null)
                Destroy(_redMaterial);
        }
    }
}