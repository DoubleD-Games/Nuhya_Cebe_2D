using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Отображает корпуса и башни техники направленными спрайтами через GPU Instancing.
    /// Профили назначаются по отдельному ECS-идентификатору визуальной модели.
    /// </summary>
    public sealed class UnitVehicleSpritePresentation : MonoBehaviour
    {
        private const int MAX_BATCH_SIZE = 1023;
        private const int MAX_INSTANCES_PER_FRAME = 4096;
        private const float DRAW_Z = -0.02f;

        [Header("Профили визуальных моделей")]
        [Tooltip("Индекс массива соответствует UnitVisualProfileId.Value. Профиль независим от тактической роли юнита.")]
        [FormerlySerializedAs("profilesByRole")]
        [SerializeField] private UnitVehicleVisualProfile[] profilesById =
            new UnitVehicleVisualProfile[6];

        [Header("Отображение")]
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField] private bool showDebugMessages = true;

        private readonly Dictionary<Sprite, List<Matrix4x4>> _bodyInstancesBySprite =
            new Dictionary<Sprite, List<Matrix4x4>>();

        private readonly Dictionary<Sprite, List<Matrix4x4>> _turretInstancesBySprite =
            new Dictionary<Sprite, List<Matrix4x4>>();

        private readonly Dictionary<Sprite, Mesh> _meshesBySprite =
            new Dictionary<Sprite, Mesh>();

        private readonly Dictionary<Texture2D, Material> _materialsByTexture =
            new Dictionary<Texture2D, Material>();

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
        private int _diagnosticBodyCount;
        private int _diagnosticTurretCount;
        private int _diagnosticDrawCalls;
        private int _diagnosticMeshFailures;
        private int _diagnosticMaterialFailures;
        private string _diagnosticRenderInfo = "отрисовка ещё не проверена";

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError("Не найден активный ECS World для визуализации техники.");
                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;
            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovementState>(),
                ComponentType.ReadOnly<UnitVisualProfileId>()
            );

            _queryCreated = true;

            if (showDebugMessages)
                UnityEngine.Debug.Log("Система визуализации корпусов и башен техники запущена.");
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

            if (showDebugMessages && Time.unscaledTime >= _nextDiagnosticTime)
            {
                _nextDiagnosticTime = Time.unscaledTime + 2f;
                LogDiagnostics();
            }
        }

        private void CollectInstances()
        {
            ClearInstanceLists(_bodyInstancesBySprite);
            ClearInstanceLists(_turretInstancesBySprite);

            _diagnosticEntityCount = 0;
            _diagnosticProfileCount = 0;
            _diagnosticBodyCount = 0;
            _diagnosticTurretCount = 0;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            _diagnosticEntityCount = entities.Length;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                UnitVisualProfileId visualProfileId =
                    _entityManager.GetComponentData<UnitVisualProfileId>(entity);

                int profileIndex = visualProfileId.Value;

                if (profilesById == null ||
                    profileIndex < 0 ||
                    profileIndex >= profilesById.Length)
                    continue;

                UnitVehicleVisualProfile profile = profilesById[profileIndex];

                if (profile == null || !profile.HasBody)
                    continue;

                _diagnosticProfileCount++;

                UnitMovementState movementState =
                    _entityManager.GetComponentData<UnitMovementState>(entity);

                Vector2 heading = new Vector2(
                    movementState.Heading.x,
                    movementState.Heading.y
                );

                if (heading.sqrMagnitude <= 0.0001f)
                    heading = Vector2.up;
                else
                    heading.Normalize();

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                int bodyFrameIndex = UnitDirectionalSpriteSelector.GetFrameIndex(
                    heading,
                    profile.BodyFrames.Length,
                    profile.BodyFrameZeroAngle,
                    profile.BodyFramesClockwise
                );

                Sprite bodySprite = profile.BodyFrames[bodyFrameIndex];

                if (bodySprite == null)
                    continue;

                Vector2 bodySpritePivotWorld = new Vector2(
                    position.Value.x + profile.BodyPivotOffset.x,
                    position.Value.y + profile.BodyPivotOffset.y
                );

                Vector2 bodyGeometricCenterWorld =
                    bodySpritePivotWorld +
                    UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(bodySprite) * visualScale;

                Matrix4x4 bodyMatrix = Matrix4x4.TRS(
                    new Vector3(
                        bodySpritePivotWorld.x,
                        bodySpritePivotWorld.y,
                        DRAW_Z
                    ),
                    Quaternion.identity,
                    Vector3.one * visualScale
                );

                if (AddInstance(
                    _bodyInstancesBySprite,
                    bodySprite,
                    bodyMatrix))
                {
                    _diagnosticBodyCount++;
                }

                if (!profile.HasTurret)
                    continue;

                int turretFrameIndex = UnitDirectionalSpriteSelector.GetFrameIndex(
                    heading,
                    profile.TurretFrames.Length,
                    profile.TurretFrameZeroAngle,
                    profile.TurretFramesClockwise
                );

                Sprite turretSprite = profile.TurretFrames[turretFrameIndex];

                if (turretSprite == null)
                    continue;

                Vector2 bodyMountWorld =
                    bodyGeometricCenterWorld +
                    profile.GetBodyTurretMountOffset(bodyFrameIndex) * visualScale;

                Vector2 turretMountOffsetForFrame =
                    UnitDirectionalSpriteSelector.RotateOffsetForFrame(
                        profile.TurretMountOffset,
                        turretFrameIndex,
                        profile.TurretFrames.Length,
                        profile.TurretFramesClockwise
                    );

                // Геометрический центр башни вычисляется из условия точного совпадения точек крепления.
                Vector2 turretGeometricCenterWorld =
                    bodyMountWorld - turretMountOffsetForFrame * visualScale;

                // Смещение центра прямоугольника переводит геометрический центр в фактический Sprite Pivot.
                Vector2 turretSpritePivotWorld =
                    turretGeometricCenterWorld -
                    UnitDirectionalSpriteSelector.GetSpriteRectCenterOffset(turretSprite) * visualScale;

                Matrix4x4 turretMatrix = Matrix4x4.TRS(
                    new Vector3(
                        turretSpritePivotWorld.x,
                        turretSpritePivotWorld.y,
                        DRAW_Z
                    ),
                    Quaternion.identity,
                    Vector3.one * visualScale
                );

                if (AddInstance(
                    _turretInstancesBySprite,
                    turretSprite,
                    turretMatrix))
                {
                    _diagnosticTurretCount++;
                }
            }
        }

        private static void ClearInstanceLists(
            Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            foreach (List<Matrix4x4> matrices in instances.Values)
                matrices.Clear();
        }

        private bool AddInstance(
            Dictionary<Sprite, List<Matrix4x4>> instances,
            Sprite sprite,
            Matrix4x4 matrix)
        {
            if (!instances.TryGetValue(sprite, out List<Matrix4x4> matrices))
            {
                matrices = new List<Matrix4x4>(64);
                instances.Add(sprite, matrices);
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

                return false;
            }

            matrices.Add(matrix);
            return true;
        }

        private void DrawInstances()
        {
            // Сначала отправляем корпуса, затем башни, чтобы башня рисовалась поверх своего корпуса.
            DrawInstanceCollection(_bodyInstancesBySprite);
            DrawInstanceCollection(_turretInstancesBySprite);
        }

        private void DrawInstanceCollection(
            Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            foreach (KeyValuePair<Sprite, List<Matrix4x4>> pair in instances)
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
            int bodyInstances = CountInstances(_bodyInstancesBySprite);
            int turretInstances = CountInstances(_turretInstancesBySprite);

            string cameraInfo = activeCamera == null
                ? "камера Main не найдена"
                : "камера=" + activeCamera.name +
                  ", слой рендерера видим=" +
                  ((activeCamera.cullingMask & (1 << gameObject.layer)) != 0);

            UnityEngine.Debug.Log(
                "[Диагностика техники] " +
                "ECS-юнитов: " + _diagnosticEntityCount +
                "; юнитов с профилем: " + _diagnosticProfileCount +
                "; корпусов в очереди: " + bodyInstances +
                "; башен в очереди: " + turretInstances +
                "; добавлено корпусов: " + _diagnosticBodyCount +
                "; добавлено башен: " + _diagnosticTurretCount +
                "; вызовов GPU-отрисовки за кадр: " + _diagnosticDrawCalls +
                "; ошибок Mesh: " + _diagnosticMeshFailures +
                "; ошибок Material: " + _diagnosticMaterialFailures +
                "; слой объекта: " + gameObject.layer +
                "; " + cameraInfo +
                "; рендер-данные: " + _diagnosticRenderInfo + "."
            );
        }

        private static int CountInstances(
            Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            int count = 0;

            foreach (List<Matrix4x4> matrices in instances.Values)
                count += matrices.Count;

            return count;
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

            // Используем штатный URP Unlit Shader для отрисовки прозрачных спрайтов.
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

            if (shader == null || !shader.isSupported)
            {
                UnityEngine.Debug.LogError(
                    "Не найден или не поддерживается URP Unlit Shader для визуализации техники."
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
            _bodyInstancesBySprite.Clear();
            _turretInstancesBySprite.Clear();
        }
    }
}