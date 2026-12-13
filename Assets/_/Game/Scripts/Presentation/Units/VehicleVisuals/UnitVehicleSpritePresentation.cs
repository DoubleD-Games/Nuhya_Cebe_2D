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
    /// Отображает корпуса техники направленными спрайтами через GPU Instancing.
    /// Профили назначаются по временной таблице тактических ролей.
    /// </summary>
    public sealed class UnitVehicleSpritePresentation : MonoBehaviour
    {
        private const int MAX_BATCH_SIZE = 1023;
        private const int MAX_INSTANCES_PER_FRAME = 4096;
        private const float MOVEMENT_EPSILON_SQ = 0.0001f;
        private const float DRAW_Z = -0.02f;

        [Header("Профили по ролям")]
        [Tooltip("Индекс массива соответствует числовому значению UnitRole. Пустая ячейка отключает спрайтовую визуализацию этой роли.")]
        [SerializeField] private UnitVehicleVisualProfile[] profilesByRole =
            new UnitVehicleVisualProfile[6];

        [Header("Отображение")]
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField] private bool showDebugMessages = true;

        private readonly Dictionary<Sprite, List<Matrix4x4>> _instancesBySprite =
            new Dictionary<Sprite, List<Matrix4x4>>();

        private readonly Dictionary<Sprite, Mesh> _meshesBySprite =
            new Dictionary<Sprite, Mesh>();

        private readonly Dictionary<Texture2D, Material> _materialsByTexture =
            new Dictionary<Texture2D, Material>();

        private readonly Dictionary<Entity, float> _bodyAngles =
            new Dictionary<Entity, float>();

        private readonly HashSet<Entity> _activeEntities = new HashSet<Entity>();
        private readonly List<Entity> _entitiesToRemove = new List<Entity>();
        private readonly Matrix4x4[] _batchMatrices =
            new Matrix4x4[MAX_BATCH_SIZE];

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private World _world;
        private bool _queryCreated;
        private bool _capacityWarningShown;
        private float _nextDiagnosticTime;
        private int _diagnosticEntityCount;
        private int _diagnosticProfileCount;
        private int _diagnosticSpriteCount;
        private int _diagnosticDrawCalls;
        private int _diagnosticMeshFailures;
        private int _diagnosticMaterialFailures;
        private string _diagnosticRenderInfo = "отрисовка ещё не проверена";

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError("Не найден активный ECS World для визуализации корпусов техники.");
                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;
            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovement>(),
                ComponentType.ReadOnly<UnitRoleComponent>()
            );

            _queryCreated = true;

            if (showDebugMessages)
                UnityEngine.Debug.Log("Система направленной визуализации корпусов техники запущена.");
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            // Обновляем визуальное направление каждый кадр для плавного поворота корпуса.
            CollectInstances(Time.deltaTime);

            _diagnosticDrawCalls = 0;
            _diagnosticMeshFailures = 0;
            _diagnosticMaterialFailures = 0;
            _diagnosticRenderInfo = "отрисовка ещё не проверена";

            DrawInstances();

            if (showDebugMessages && Time.unscaledTime >= _nextDiagnosticTime)
            {
                _nextDiagnosticTime = Time.unscaledTime + 2f;
                LogDiagnostics();
            }
        }

        private void CollectInstances(float deltaTime)
        {
            foreach (List<Matrix4x4> matrices in _instancesBySprite.Values)
                matrices.Clear();

            _activeEntities.Clear();
            _diagnosticEntityCount = 0;
            _diagnosticProfileCount = 0;
            _diagnosticSpriteCount = 0;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            _diagnosticEntityCount = entities.Length;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                UnitRoleComponent roleComponent =
                    _entityManager.GetComponentData<UnitRoleComponent>(entity);

                int roleIndex = (int)roleComponent.Value;

                if (profilesByRole == null ||
                    roleIndex < 0 ||
                    roleIndex >= profilesByRole.Length)
                    continue;

                UnitVehicleVisualProfile profile = profilesByRole[roleIndex];

                if (profile == null || !profile.HasBody)
                    continue;

                _diagnosticProfileCount++;
                _activeEntities.Add(entity);

                UnitMovement movement =
                    _entityManager.GetComponentData<UnitMovement>(entity);

                Vector2 movementDirection = new Vector2(
                    movement.Direction.x,
                    movement.Direction.y
                );

                bool isMoving = movement.Speed > 0.001f &&
                    movementDirection.sqrMagnitude > MOVEMENT_EPSILON_SQ;

                if (isMoving)
                {
                    movementDirection.Normalize();
                    float targetAngle = Mathf.Atan2(
                        movementDirection.x,
                        movementDirection.y
                    ) * Mathf.Rad2Deg;

                    if (_bodyAngles.TryGetValue(entity, out float currentAngle))
                    {
                        currentAngle = Mathf.MoveTowardsAngle(
                            currentAngle,
                            targetAngle,
                            profile.BodyTurnSpeed * deltaTime
                        );
                        _bodyAngles[entity] = currentAngle;
                    }
                    else
                    {
                        // При первом появлении движущейся машины сразу задаём её фактический курс.
                        _bodyAngles.Add(entity, targetAngle);
                    }
                }
                else if (!_bodyAngles.ContainsKey(entity))
                {
                    // Если юнит ещё не двигался, корпус направлен вверх.
                    _bodyAngles.Add(entity, 0f);
                }

                float bodyAngle = _bodyAngles[entity];
                Vector2 visualDirection = new Vector2(
                    Mathf.Sin(bodyAngle * Mathf.Deg2Rad),
                    Mathf.Cos(bodyAngle * Mathf.Deg2Rad)
                );

                Sprite sprite = UnitDirectionalSpriteSelector.GetSprite(
                    profile.BodyFrames,
                    visualDirection,
                    profile.BodyFrameZeroAngle,
                    profile.BodyFramesClockwise
                );

                if (sprite == null)
                    continue;

                _diagnosticSpriteCount++;

                if (!_instancesBySprite.TryGetValue(sprite, out List<Matrix4x4> matrices))
                {
                    matrices = new List<Matrix4x4>(64);
                    _instancesBySprite.Add(sprite, matrices);
                }

                if (matrices.Count >= MAX_INSTANCES_PER_FRAME)
                {
                    if (!_capacityWarningShown)
                    {
                        _capacityWarningShown = true;
                        UnityEngine.Debug.LogWarning(
                            "Достигнут лимит экземпляров одного кадра спрайта. " +
                            "Часть техники не будет отображена."
                        );
                    }

                    continue;
                }

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                Vector2 pivotOffset = profile.BodyPivotOffset;

                Vector3 worldPosition = new Vector3(
                    position.Value.x + pivotOffset.x,
                    position.Value.y + pivotOffset.y,
                    DRAW_Z
                );

                matrices.Add(Matrix4x4.TRS(
                    worldPosition,
                    Quaternion.identity,
                    Vector3.one * visualScale
                ));
            }

            _entitiesToRemove.Clear();

            foreach (KeyValuePair<Entity, float> pair in _bodyAngles)
            {
                if (!_activeEntities.Contains(pair.Key))
                    _entitiesToRemove.Add(pair.Key);
            }

            for (int i = 0; i < _entitiesToRemove.Count; i++)
                _bodyAngles.Remove(_entitiesToRemove[i]);
        }

        private void DrawInstances()
        {
            foreach (KeyValuePair<Sprite, List<Matrix4x4>> pair in _instancesBySprite)
            {
                Sprite sprite = pair.Key;
                List<Matrix4x4> matrices = pair.Value;

                if (matrices.Count == 0)
                    continue;

                Mesh mesh = GetSpriteMesh(sprite);
                Material material = GetSpriteMaterial(sprite);

                if (string.IsNullOrEmpty(_diagnosticRenderInfo) ||
                    _diagnosticRenderInfo == "отрисовка ещё не проверена")
                {
                    if (mesh != null && material != null)
                    {
                        Bounds bounds = mesh.bounds;
                        _diagnosticRenderInfo =
                            "шейдер=" + material.shader.name +
                            "; instancing=" + material.enableInstancing +
                            "; очередь=" + material.renderQueue +
                            "; текстура=" + sprite.texture.width + "x" + sprite.texture.height +
                            "; вершин=" + mesh.vertexCount +
                            "; границы Mesh=" + bounds +
                            "; границы Sprite=" + sprite.bounds;
                    }
                }

                if (mesh == null)
                {
                    _diagnosticMeshFailures++;
                    continue;
                }

                if (material == null)
                {
                    _diagnosticMaterialFailures++;
                    continue;
                }

                int offset = 0;

                while (offset < matrices.Count)
                {
                    int batchCount = math.min(
                        MAX_BATCH_SIZE,
                        matrices.Count - offset
                    );

                    for (int i = 0; i < batchCount; i++)
                        _batchMatrices[i] = matrices[offset + i];

                    Graphics.DrawMeshInstanced(
                        mesh,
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

                    _diagnosticDrawCalls++;
                    offset += batchCount;
                }
            }
        }

        private void LogDiagnostics()
        {
            Camera activeCamera = Camera.main;
            int instanceCount = 0;

            foreach (List<Matrix4x4> matrices in _instancesBySprite.Values)
                instanceCount += matrices.Count;

            string cameraInfo = activeCamera == null
                ? "камера Main не найдена"
                : "камера=" + activeCamera.name +
                  ", слой рендерера видим=" +
                  ((activeCamera.cullingMask & (1 << gameObject.layer)) != 0);

            UnityEngine.Debug.Log(
                "[Диагностика корпусов] " +
                "ECS-юнитов: " + _diagnosticEntityCount +
                "; юнитов с профилем: " + _diagnosticProfileCount +
                "; выбрано спрайтов: " + _diagnosticSpriteCount +
                "; экземпляров в очереди: " + instanceCount +
                "; вызовов GPU-отрисовки за кадр: " + _diagnosticDrawCalls +
                "; ошибок Mesh: " + _diagnosticMeshFailures +
                "; ошибок Material: " + _diagnosticMaterialFailures +
                "; слой объекта: " + gameObject.layer +
                "; " + cameraInfo +
                "; рендер-данные: " + _diagnosticRenderInfo + "."
            );
        }

        private Mesh GetSpriteMesh(Sprite sprite)
        {
            if (_meshesBySprite.TryGetValue(sprite, out Mesh cachedMesh))
                return cachedMesh;

            Vector2[] sourceVertices = sprite.vertices;
            Vector2[] sourceUvs = sprite.uv;
            ushort[] sourceTriangles = sprite.triangles;

            Vector3[] vertices = new Vector3[sourceVertices.Length];

            for (int i = 0; i < sourceVertices.Length; i++)
                vertices[i] = new Vector3(
                    sourceVertices[i].x,
                    sourceVertices[i].y,
                    0f
                );

            int[] triangles = new int[sourceTriangles.Length];

            for (int i = 0; i < sourceTriangles.Length; i++)
                triangles[i] = sourceTriangles[i];

            Mesh mesh = new Mesh
            {
                name = "Геометрия спрайта " + sprite.name,
                vertices = vertices,
                uv = sourceUvs,
                triangles = triangles
            };

            mesh.RecalculateBounds();
            _meshesBySprite.Add(sprite, mesh);

            return mesh;
        }

        private Material GetSpriteMaterial(Sprite sprite)
        {
            Texture2D texture = sprite.texture;

            if (_materialsByTexture.TryGetValue(texture, out Material cachedMaterial))
                return cachedMaterial;

            // Используем тот же штатный URP Unlit Shader, что и проверенная визуализация тактических силуэтов.
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (shader == null || !shader.isSupported)
            {
                UnityEngine.Debug.LogError(
                    "Не найден или не поддерживается URP Unlit Shader для визуализации корпусов техники."
                );
                return null;
            }

            Material material = new Material(shader)
            {
                name = "Материал техники " + texture.name,
                mainTexture = texture,
                enableInstancing = true,
                renderQueue = (int)RenderQueue.Transparent
            };

            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_Color", Color.white);

            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);

            if (material.HasProperty("_MainTex"))
                material.SetTexture("_MainTex", texture);

            if (material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)CullMode.Off);

            if (!material.enableInstancing)
                UnityEngine.Debug.LogError("GPU Instancing отключён у материала техники.");

            _materialsByTexture.Add(texture, material);
            return material;
        }

        private void OnDestroy()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _unitQuery.Dispose();
                _queryCreated = false;
            }

            foreach (Mesh mesh in _meshesBySprite.Values)
            {
                if (mesh != null)
                    Destroy(mesh);
            }

            foreach (Material material in _materialsByTexture.Values)
            {
                if (material != null)
                    Destroy(material);
            }

            _meshesBySprite.Clear();
            _materialsByTexture.Clear();
            _instancesBySprite.Clear();
            _bodyAngles.Clear();
        }
    }
}