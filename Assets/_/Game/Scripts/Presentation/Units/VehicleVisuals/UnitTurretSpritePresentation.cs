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
    /// Отображает башни техники отдельным слоем через GPU Instancing.
    /// </summary>
    public sealed class UnitTurretSpritePresentation : MonoBehaviour
    {
        private const int MAX_BATCH_SIZE = 1023;
        private const int MAX_INSTANCES_PER_FRAME = 4096;
        private const float DRAW_Z = -0.03f;

        [Header("Профили по ролям")]
        [Tooltip("Назначьте те же профили, что используются компонентом визуализации корпуса.")]
        [SerializeField] private UnitVehicleVisualProfile[] profilesByRole =
            new UnitVehicleVisualProfile[6];

        [Header("Отображение")]
        [SerializeField, Min(0.01f)] private float visualScale = 1f;

        [Header("Отладка точки крепления башни")]
        [SerializeField] private bool showMountPointDebug = true;
        [SerializeField, Min(0.01f)] private float mountPointDebugSize = 0.16f;

        private readonly Dictionary<Sprite, List<Matrix4x4>> _instancesBySprite =
            new Dictionary<Sprite, List<Matrix4x4>>();
        private readonly Dictionary<Sprite, Mesh> _meshesBySprite =
            new Dictionary<Sprite, Mesh>();
        private readonly Dictionary<Texture2D, Material> _materialsByTexture =
            new Dictionary<Texture2D, Material>();
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[MAX_BATCH_SIZE];

        private readonly List<Vector3> _debugBodyCenters = new List<Vector3>(256);
        private readonly List<Vector3> _debugMountPoints = new List<Vector3>(256);
        private readonly List<Vector3> _debugTurretCenters = new List<Vector3>(256);
        private readonly List<Vector3> _debugPivotPoints = new List<Vector3>(256);
        private Material _debugMaterial;

        private EntityManager _entityManager;
        private EntityQuery _turretQuery;
        private World _world;
        private bool _queryCreated;
        private bool _capacityWarningShown;
        private float _nextDiagnosticTime;

        private int _diagnosticEntityCount;
        private int _diagnosticValidRoleCount;
        private int _diagnosticProfileCount;
        private int _diagnosticTurretProfileCount;
        private int _diagnosticNonNullFrameCount;
        private int _diagnosticSpriteCount;
        private int _diagnosticNullSpriteCount;
        private int _diagnosticDrawCalls;
        private int _diagnosticMeshFailures;
        private int _diagnosticMaterialFailures;
        private string _diagnosticRenderInfo = "отрисовка ещё не проверена";

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError("Не найден активный ECS World для визуализации башен.");
                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;
            _turretQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovementState>(),
                ComponentType.ReadOnly<UnitTurretConfiguration>(),
                ComponentType.ReadOnly<UnitTurretState>(),
                ComponentType.ReadOnly<UnitRoleComponent>()
            );

            _queryCreated = true;
            UnityEngine.Debug.Log("Система визуализации башен техники запущена.");
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            CollectInstances();

            _diagnosticDrawCalls = 0;
            _diagnosticMeshFailures = 0;
            _diagnosticMaterialFailures = 0;
            _diagnosticRenderInfo = "отрисовка ещё не проверена";

            DrawInstances();

            if (Time.unscaledTime >= _nextDiagnosticTime)
            {
                _nextDiagnosticTime = Time.unscaledTime + 2f;
                LogDiagnostics();
            }
        }

        private void CollectInstances()
        {
            foreach (List<Matrix4x4> matrices in _instancesBySprite.Values)
                matrices.Clear();

            _debugBodyCenters.Clear();
            _debugMountPoints.Clear();
            _debugTurretCenters.Clear();
            _debugPivotPoints.Clear();

            _diagnosticEntityCount = 0;
            _diagnosticValidRoleCount = 0;
            _diagnosticProfileCount = 0;
            _diagnosticTurretProfileCount = 0;
            _diagnosticNonNullFrameCount = 0;
            _diagnosticSpriteCount = 0;
            _diagnosticNullSpriteCount = 0;

            using NativeArray<Entity> entities = _turretQuery.ToEntityArray(Allocator.Temp);
            _diagnosticEntityCount = entities.Length;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                int roleIndex = (int)_entityManager.GetComponentData<UnitRoleComponent>(entity).Value;

                if (profilesByRole == null || roleIndex < 0 || roleIndex >= profilesByRole.Length)
                    continue;

                _diagnosticValidRoleCount++;

                UnitVehicleVisualProfile profile = profilesByRole[roleIndex];
                if (profile == null)
                    continue;

                _diagnosticProfileCount++;

                if (!profile.HasTurret)
                    continue;

                _diagnosticTurretProfileCount++;

                for (int frameIndex = 0; frameIndex < profile.TurretFrames.Length; frameIndex++)
                {
                    if (profile.TurretFrames[frameIndex] != null)
                        _diagnosticNonNullFrameCount++;
                }

                UnitPosition position = _entityManager.GetComponentData<UnitPosition>(entity);
                UnitMovementState movement = _entityManager.GetComponentData<UnitMovementState>(entity);
                UnitTurretState turret = _entityManager.GetComponentData<UnitTurretState>(entity);

                Vector2 bodyHeading = ToDirection(movement.Heading);
                Vector2 turretHeading = ToDirection(turret.Heading);

                Sprite sprite = UnitDirectionalSpriteSelector.GetSprite(
                    profile.TurretFrames,
                    turretHeading,
                    profile.TurretFrameZeroAngle,
                    profile.TurretFramesClockwise
                );

                if (sprite == null)
                {
                    _diagnosticNullSpriteCount++;
                    continue;
                }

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
                            "Достигнут лимит экземпляров одного кадра башни. Часть башен не будет отображена."
                        );
                    }
                    continue;
                }

                // Определяем тот же кадр корпуса, который использует визуализатор корпуса.
                Vector2 bodyFrameHeading = GetBodyFrameDirection(profile, movement.Heading);
                Sprite bodySprite = UnitDirectionalSpriteSelector.GetSprite(
                    profile.BodyFrames,
                    ToDirection(movement.Heading),
                    profile.BodyFrameZeroAngle,
                    profile.BodyFramesClockwise
                );

                // Визуализатор корпуса ставит Mesh в BodyPivotOffset, а его геометрия смещена относительно Sprite Pivot.
                // Поэтому центр изображения корпуса дополнительно учитывает bounds.center выбранного кадра.
                Vector2 bodySpriteCenter = bodySprite != null
                    ? (Vector2)bodySprite.bounds.center
                    : Vector2.zero;

                Vector2 bodyCenter = new Vector2(
                    position.Value.x + profile.BodyPivotOffset.x + bodySpriteCenter.x,
                    position.Value.y + profile.BodyPivotOffset.y + bodySpriteCenter.y
                );

                // Обе точки используют один и тот же кадр корпуса и одну систему координат.
                // Это синхронизирует визуальное крепление с точкой, от которой ECS наводит башню.
                Vector2 profileMountOffset = profile.TurretMountOffset;
                Vector2 mountOffset = RotateLocalOffset(profileMountOffset, bodyFrameHeading);
                Vector2 mountPoint2D = bodyCenter + mountOffset;

                UnitTurretConfiguration turretConfiguration =
                    _entityManager.GetComponentData<UnitTurretConfiguration>(entity);

                float2 mountOffsetEcs = new float2(profileMountOffset.x, profileMountOffset.y);
                float2 visualCenterOffsetEcs = new float2(
                    profile.BodyPivotOffset.x + bodySpriteCenter.x,
                    profile.BodyPivotOffset.y + bodySpriteCenter.y
                );
                float2 mountHeadingEcs = new float2(bodyFrameHeading.x, bodyFrameHeading.y);

                if (math.distancesq(turretConfiguration.MountOffset, mountOffsetEcs) > 0.000001f ||
                    math.distancesq(turretConfiguration.VisualCenterOffset, visualCenterOffsetEcs) > 0.000001f ||
                    math.distancesq(turretConfiguration.MountHeading, mountHeadingEcs) > 0.000001f)
                {
                    turretConfiguration.MountOffset = mountOffsetEcs;
                    turretConfiguration.VisualCenterOffset = visualCenterOffsetEcs;
                    turretConfiguration.MountHeading = mountHeadingEcs;
                    _entityManager.SetComponentData(entity, turretConfiguration);
                }

                // PivotOffset задаётся относительно визуального центра изображения башни.
                // Геометрия Sprite может быть смещена относительно его pivot, поэтому bounds.center
                // также учитывается при размещении изображения и отладочных маркеров.
                Vector2 pivotOffset = RotateLocalOffset(profile.TurretPivotOffset, turretHeading);
                Vector2 turretSpriteCenter = (Vector2)sprite.bounds.center;
                Vector2 turretMeshOrigin = mountPoint2D - pivotOffset - turretSpriteCenter;
                Vector2 turretImageCenter = turretMeshOrigin + turretSpriteCenter;

                Vector3 mountPoint = new Vector3(mountPoint2D.x, mountPoint2D.y, -0.01f);
                Vector3 bodyCenterWorld = new Vector3(bodyCenter.x, bodyCenter.y, -0.01f);
                Vector3 turretCenterWorld = new Vector3(turretImageCenter.x, turretImageCenter.y, -0.01f);
                Vector3 pivotPoint = new Vector3(
                    turretImageCenter.x + pivotOffset.x,
                    turretImageCenter.y + pivotOffset.y,
                    -0.01f
                );

                if (showMountPointDebug)
                {
                    _debugBodyCenters.Add(bodyCenterWorld);
                    _debugMountPoints.Add(mountPoint);
                    _debugTurretCenters.Add(turretCenterWorld);
                    _debugPivotPoints.Add(pivotPoint);
                }

                Vector3 worldPosition = new Vector3(
                    turretMeshOrigin.x,
                    turretMeshOrigin.y,
                    DRAW_Z
                );

                matrices.Add(Matrix4x4.TRS(
                    worldPosition,
                    Quaternion.identity,
                    Vector3.one * visualScale
                ));
            }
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
                        _diagnosticRenderInfo =
                            "шейдер=" + material.shader.name +
                            "; instancing=" + material.enableInstancing +
                            "; очередь=" + material.renderQueue +
                            "; текстура=" + sprite.texture.width + "x" + sprite.texture.height +
                            "; вершин=" + mesh.vertexCount +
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
                    int batchCount = math.min(MAX_BATCH_SIZE, matrices.Count - offset);
                    for (int i = 0; i < batchCount; i++)
                        _batchMatrices[i] = matrices[offset + i];

                    Graphics.DrawMeshInstanced(
                        mesh, 0, material, _batchMatrices, batchCount, null,
                        ShadowCastingMode.Off, false, gameObject.layer, null,
                        LightProbeUsage.Off, null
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
                  ", слой объекта видим камерой=" +
                  ((activeCamera.cullingMask & (1 << gameObject.layer)) != 0);

            UnityEngine.Debug.Log(
                "[Диагностика башен] " +
                "ECS-юнитов с компонентами башни: " + _diagnosticEntityCount +
                "; допустимых индексов ролей: " + _diagnosticValidRoleCount +
                "; назначенных профилей: " + _diagnosticProfileCount +
                "; профилей с башней: " + _diagnosticTurretProfileCount +
                "; непустых кадров башни: " + _diagnosticNonNullFrameCount +
                "; выбранных спрайтов: " + _diagnosticSpriteCount +
                "; спрайтов не выбрано: " + _diagnosticNullSpriteCount +
                "; экземпляров в очереди: " + instanceCount +
                "; вызовов GPU-отрисовки: " + _diagnosticDrawCalls +
                "; ошибок Mesh: " + _diagnosticMeshFailures +
                "; ошибок Material: " + _diagnosticMaterialFailures +
                "; слой объекта: " + gameObject.layer +
                "; " + cameraInfo +
                "; рендер-данные: " + _diagnosticRenderInfo + "."
            );
        }

        private void OnRenderObject()
        {
            if (!showMountPointDebug || !_queryCreated ||
                _debugBodyCenters.Count == 0)
                return;

            if (_debugMaterial == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null || !shader.isSupported)
                    return;

                _debugMaterial = new Material(shader)
                {
                    name = "Отладочный материал точек башни",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _debugMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
                _debugMaterial.SetInt("_ZWrite", 0);
                _debugMaterial.SetInt("_Cull", (int)CullMode.Off);
                _debugMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _debugMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            }

            _debugMaterial.SetPass(0);
            GL.PushMatrix();
            GL.MultMatrix(Matrix4x4.identity);
            GL.Begin(GL.LINES);

            float size = mountPointDebugSize;

            for (int i = 0; i < _debugBodyCenters.Count; i++)
            {
                Vector3 body = _debugBodyCenters[i];
                Vector3 mount = _debugMountPoints[i];
                Vector3 turret = _debugTurretCenters[i];
                Vector3 pivot = _debugPivotPoints[i];

                // Белый крест — центр изображения корпуса.
                DrawDebugCross(body, size, Color.white);

                // Красный крест и линия — точка крепления на корпусе.
                DrawDebugCross(mount, size, Color.red);
                DrawDebugLine(body, mount, Color.red);

                // Жёлтый крест — центр изображения башни.
                DrawDebugCross(turret, size, Color.yellow);

                // Голубая окружность и линия — pivot башни.
                DrawDebugCircle(pivot, size * 0.65f, Color.cyan, 24);
                DrawDebugLine(turret, pivot, Color.cyan);

                // Жёлтая линия должна иметь нулевую длину при совпадении точек.
                DrawDebugLine(mount, pivot, Color.yellow);
            }

            GL.End();
            GL.PopMatrix();
        }

        private static void DrawDebugCross(Vector3 center, float size, Color color)
        {
            GL.Color(color);
            GL.Vertex(center + Vector3.left * size);
            GL.Vertex(center + Vector3.right * size);
            GL.Vertex(center + Vector3.down * size);
            GL.Vertex(center + Vector3.up * size);
        }

        private static void DrawDebugLine(Vector3 start, Vector3 end, Color color)
        {
            GL.Color(color);
            GL.Vertex(start);
            GL.Vertex(end);
        }

        private static void DrawDebugCircle(Vector3 center, float radius, Color color, int segments)
        {
            GL.Color(color);
            for (int i = 0; i < segments; i++)
            {
                float angleA = (Mathf.PI * 2f * i) / segments;
                float angleB = (Mathf.PI * 2f * (i + 1)) / segments;

                GL.Vertex(center + new Vector3(
                    Mathf.Cos(angleA) * radius,
                    Mathf.Sin(angleA) * radius,
                    0f
                ));
                GL.Vertex(center + new Vector3(
                    Mathf.Cos(angleB) * radius,
                    Mathf.Sin(angleB) * radius,
                    0f
                ));
            }
        }

        private static Vector2 ToDirection(float2 value)
        {
            Vector2 direction = new Vector2(value.x, value.y);
            return direction.sqrMagnitude <= 0.0001f ? Vector2.right : direction.normalized;
        }

        private static Vector2 GetBodyFrameDirection(
            UnitVehicleVisualProfile profile,
            float2 bodyHeading)
        {
            Vector2 direction = new Vector2(bodyHeading.x, bodyHeading.y);

            if (direction.sqrMagnitude <= 0.0001f)
                direction = Vector2.up;
            else
                direction.Normalize();

            int frameCount = profile.BodyFrames.Length;
            int frameIndex = UnitDirectionalSpriteSelector.GetFrameIndex(
                direction,
                frameCount,
                profile.BodyFrameZeroAngle,
                profile.BodyFramesClockwise
            );

            float frameStep = 360f / frameCount;
            float frameDirection = profile.BodyFramesClockwise ? 1f : -1f;
            float frameAngle = profile.BodyFrameZeroAngle +
                frameDirection * frameIndex * frameStep;
            float radians = frameAngle * Mathf.Deg2Rad;

            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        private static Vector2 RotateLocalOffset(Vector2 localOffset, Vector2 forward)
        {
            // Локальная ось Y направлена вперёд, локальная X — вправо.
            Vector2 right = new Vector2(forward.y, -forward.x);
            return right * localOffset.x + forward * localOffset.y;
        }

        private Mesh GetSpriteMesh(Sprite sprite)
        {
            if (_meshesBySprite.TryGetValue(sprite, out Mesh cachedMesh))
                return cachedMesh;

            Vector2[] sourceVertices = sprite.vertices;
            Vector2[] sourceUvs = sprite.uv;
            ushort[] sourceTriangles = sprite.triangles;
            Vector3[] vertices = new Vector3[sourceVertices.Length];

            // Переносим геометрию так, чтобы начало координат Mesh совпадало с центром изображения.
            // Это делает TurretPivotOffset независимым от Pivot, заданного в Sprite Editor.
            Vector2 spriteCenter = sprite.bounds.center;

            for (int i = 0; i < sourceVertices.Length; i++)
            {
                vertices[i] = new Vector3(
                    sourceVertices[i].x - spriteCenter.x,
                    sourceVertices[i].y - spriteCenter.y,
                    0f
                );
            }

            int[] triangles = new int[sourceTriangles.Length];
            for (int i = 0; i < sourceTriangles.Length; i++)
                triangles[i] = sourceTriangles[i];

            Mesh mesh = new Mesh
            {
                name = "Геометрия башни " + sprite.name,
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

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null || !shader.isSupported)
            {
                UnityEngine.Debug.LogError("Не найден URP Unlit Shader для визуализации башен.");
                return null;
            }

            Material material = new Material(shader)
            {
                name = "Материал башни " + texture.name,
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

            _materialsByTexture.Add(texture, material);
            return material;
        }

        private void OnDestroy()
        {
            if (_queryCreated && _world != null && _world.IsCreated)
            {
                _turretQuery.Dispose();
                _queryCreated = false;
            }

            foreach (Mesh mesh in _meshesBySprite.Values)
                if (mesh != null) Destroy(mesh);
            foreach (Material material in _materialsByTexture.Values)
                if (material != null) Destroy(material);

            _meshesBySprite.Clear();
            _materialsByTexture.Clear();
            _instancesBySprite.Clear();
            _debugBodyCenters.Clear();
            _debugMountPoints.Clear();
            _debugTurretCenters.Clear();
            _debugPivotPoints.Clear();

            if (_debugMaterial != null)
                Destroy(_debugMaterial);
        }
    }
}