using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.UI
{
    /// <summary>
    /// Отображает игровые индикаторы выделения и геометрию выбранных формаций.
    /// </summary>
    public sealed class UnitSelectionPresentation : MonoBehaviour
    {
        private const float REFRESH_INTERVAL = 0.1f;
        private const float SELECTION_CIRCLE_RADIUS = 0.9f;
        private const float SELECTION_RING_Z = -0.04f;
        private const float FORMATION_OVERLAY_Z = -0.06f;
        private const float PATH_PREVIEW_Z = -0.075f;
        private const float FORMATION_LINE_WIDTH = 0.045f;
        private const float PATH_LINE_WIDTH = 0.11f;
        private const float PATH_ARC_THRESHOLD = 0.015f;
        private const int PATH_ARC_SEGMENTS_PER_RADIAN = 12;
        private const int CIRCLE_SEGMENTS = 48;
        private const int MAX_SELECTED_INSTANCES = 4096;
        private const int MAX_BATCH_SIZE = 1023;

        private static readonly Color SELECTION_COLOR =
            new Color(0.12f, 0.82f, 1f, 1f);

        private static readonly Color FORMATION_COLOR =
            new Color(1f, 0.78f, 0.18f, 1f);

        private static readonly Color[] PATH_COLORS =
        {
            new Color(0.12f, 0.95f, 0.28f, 1f),
            new Color(1f, 0.88f, 0.08f, 1f),
            new Color(1f, 0.12f, 0.12f, 1f),
            new Color(1f, 0.12f, 0.12f, 1f),
            new Color(1f, 0.88f, 0.08f, 1f)
        };

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private World _world;

        private bool _queryCreated;
        private bool _capacityWarningShown;
        private float _nextRefreshTime;

        private readonly Matrix4x4[] _selectionMatrices =
            new Matrix4x4[MAX_SELECTED_INSTANCES];

        private readonly Matrix4x4[] _batchMatrices =
            new Matrix4x4[MAX_BATCH_SIZE];

        private readonly List<Vector3> _formationVertices =
            new List<Vector3>(256);

        private readonly List<int> _formationTriangles =
            new List<int>(384);

        private readonly HashSet<Entity> _processedFormationGroups =
            new HashSet<Entity>();

        private readonly List<Vector3>[] _pathVertices =
        {
            new List<Vector3>(128),
            new List<Vector3>(128),
            new List<Vector3>(128),
            new List<Vector3>(128),
            new List<Vector3>(128)
        };

        private readonly List<int>[] _pathTriangles =
        {
            new List<int>(192),
            new List<int>(192),
            new List<int>(192),
            new List<int>(192),
            new List<int>(192)
        };

        private readonly Mesh[] _pathMeshes = new Mesh[5];
        private readonly Material[] _pathMaterials = new Material[5];

        private Mesh _selectionRingMesh;
        private Mesh _formationOverlayMesh;
        private Material _selectionMaterial;
        private Material _formationMaterial;

        private int _selectionInstanceCount;
        private int _formationGroupCount;

        private int _selectedCount;
        private int _blueCount;
        private int _redCount;

        private float _totalHealth;
        private float _totalMaxHealth;

        private bool _hasSingleUnit;
        private float _singleHealth;
        private float _singleMaxHealth;
        private float _singleDamage;
        private float _singleRange;
        private float _singleReload;
        private int _singleTeam;

        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError(
                    "Не найден активный ECS World."
                );

                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;

            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitPlayerOrder>(),
                ComponentType.ReadOnly<UnitHealth>(),
                ComponentType.ReadOnly<UnitTeam>(),
                ComponentType.ReadOnly<UnitWeaponStats>(),
                ComponentType.ReadOnly<UnitMovementPlanState>(),
                ComponentType.ReadOnly<UnitMovementWaypoint>()
            );

            _queryCreated = true;

            _selectionRingMesh = CreateSelectionRingMesh();
            _formationOverlayMesh = new Mesh
            {
                name = "Контур выбранной формации",
                indexFormat = IndexFormat.UInt32
            };

            for (int i = 0; i < _pathMeshes.Length; i++)
            {
                _pathMeshes[i] = new Mesh
                {
                    name = "Предпросмотр маршрута " + i,
                    indexFormat = IndexFormat.UInt32
                };

                _pathMaterials[i] = CreateMaterial(
                    PATH_COLORS[i],
                    "Материал предпросмотра маршрута " + i
                );
            }

            _selectionMaterial = CreateMaterial(
                SELECTION_COLOR,
                "Материал индикатора выделения"
            );

            _formationMaterial = CreateMaterial(
                FORMATION_COLOR,
                "Материал контура формации"
            );

            bool pathMaterialsCreated = true;

            for (int i = 0; i < _pathMaterials.Length; i++)
            {
                if (_pathMaterials[i] == null)
                    pathMaterialsCreated = false;
            }

            if (_selectionMaterial == null ||
                _formationMaterial == null ||
                !pathMaterialsCreated)
            {
                UnityEngine.Debug.LogError(
                    "Не найден подходящий Unlit Shader для индикаторов выделения."
                );

                enabled = false;
                return;
            }

            UnityEngine.Debug.Log(
                "Игровые индикаторы выделения и формаций включены."
            );
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            // ECS-данные обновляются с ограниченной частотой.
            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL;
                RefreshSelectionData();
            }

            // Команды Graphics.DrawMesh* необходимо отправлять каждый кадр.
            DrawSelectionIndicators();
        }

        private void RefreshSelectionData()
        {
            _selectionInstanceCount = 0;
            _formationGroupCount = 0;

            _selectedCount = 0;
            _blueCount = 0;
            _redCount = 0;

            _totalHealth = 0f;
            _totalMaxHealth = 0f;

            _hasSingleUnit = false;

            _formationVertices.Clear();
            _formationTriangles.Clear();
            _processedFormationGroups.Clear();

            for (int i = 0; i < _pathVertices.Length; i++)
            {
                _pathVertices[i].Clear();
                _pathTriangles[i].Clear();
            }

            Entity selectedEntity = Entity.Null;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                if (order.IsSelected == 0)
                    continue;

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                UnitHealth health =
                    _entityManager.GetComponentData<UnitHealth>(entity);

                UnitTeam team =
                    _entityManager.GetComponentData<UnitTeam>(entity);

                UnitWeaponStats weapon =
                    _entityManager.GetComponentData<UnitWeaponStats>(entity);

                _selectedCount++;

                if (team.Value == 0)
                    _blueCount++;
                else if (team.Value == 1)
                    _redCount++;

                _totalHealth += health.Current;
                _totalMaxHealth += health.Max;

                if (_selectedCount == 1)
                {
                    _hasSingleUnit = true;
                    selectedEntity = entity;

                    _singleHealth = health.Current;
                    _singleMaxHealth = health.Max;

                    _singleDamage = weapon.Damage;
                    _singleRange = weapon.Range;
                    _singleReload = weapon.ReloadTime;

                    _singleTeam = team.Value;
                }
                else
                {
                    selectedEntity = Entity.Null;
                }

                AddSelectionIndicator(position.Value);

                if (!_entityManager.HasComponent<UnitFormationMember>(entity))
                    continue;

                UnitFormationMember member =
                    _entityManager.GetComponentData<UnitFormationMember>(entity);

                if (member.Group == Entity.Null ||
                    !_entityManager.Exists(member.Group) ||
                    !_entityManager.HasComponent<UnitFormationGroup>(member.Group))
                {
                    continue;
                }

                if (!_processedFormationGroups.Add(member.Group))
                    continue;

                UnitFormationGroup group =
                    _entityManager.GetComponentData<UnitFormationGroup>(member.Group);

                UnitFormationCombatState combatState = default;
                bool hasCombatState =
                    _entityManager.HasComponent<UnitFormationCombatState>(member.Group);

                if (hasCombatState)
                {
                    combatState =
                        _entityManager.GetComponentData<UnitFormationCombatState>(
                            member.Group
                        );
                }

                AddFormationOverlay(group, combatState, hasCombatState);
            }

            if (_selectedCount == 1 && selectedEntity != Entity.Null)
                AddSelectedMovementPath(selectedEntity);

            UpdateFormationOverlayMesh();
            UpdatePathPreviewMeshes();
        }

        private void AddSelectedMovementPath(Entity entity)
        {
            if (!_entityManager.HasComponent<UnitMovementPlanState>(entity) ||
                !_entityManager.HasComponent<UnitMovementState>(entity) ||
                !_entityManager.HasComponent<UnitMovementConfiguration>(entity))
            {
                return;
            }

            UnitMovementPlanState planState =
                _entityManager.GetComponentData<UnitMovementPlanState>(entity);

            if (planState.Status != UnitMovementPlanStatus.Planned)
                return;

            UnitMovementConfiguration configuration =
                _entityManager.GetComponentData<UnitMovementConfiguration>(entity);

            if (configuration.Type != UnitMovementType.Wheeled)
                return;

            DynamicBuffer<UnitMovementWaypoint> waypoints =
                _entityManager.GetBuffer<UnitMovementWaypoint>(entity, true);

            if (waypoints.Length == 0)
                return;

            UnitPosition position =
                _entityManager.GetComponentData<UnitPosition>(entity);

            UnitMovementState movementState =
                _entityManager.GetComponentData<UnitMovementState>(entity);

            float2 previousPosition = position.Value;
            float2 previousHeading = math.normalizesafe(
                movementState.Heading,
                new float2(1f, 0f)
            );

            for (int i = 0; i < waypoints.Length; i++)
            {
                UnitMovementWaypoint waypoint = waypoints[i];

                float2 nextHeading = math.normalizesafe(
                    waypoint.Heading,
                    previousHeading
                );

                AppendMovementPathSegment(
                    previousPosition,
                    previousHeading,
                    waypoint.Position,
                    nextHeading,
                    waypoint.Gear
                );

                previousPosition = waypoint.Position;
                previousHeading = nextHeading;
            }
        }

        private void AppendMovementPathSegment(
            float2 start,
            float2 startHeading,
            float2 end,
            float2 endHeading,
            int gear)
        {
            float2 normalizedStartHeading = math.normalizesafe(
                startHeading,
                new float2(1f, 0f)
            );

            float2 normalizedEndHeading = math.normalizesafe(
                endHeading,
                normalizedStartHeading
            );

            float cross = normalizedStartHeading.x * normalizedEndHeading.y -
                normalizedStartHeading.y * normalizedEndHeading.x;

            float dot = math.clamp(
                math.dot(normalizedStartHeading, normalizedEndHeading),
                -1f,
                1f
            );

            float headingDelta = math.atan2(cross, dot);
            float chordLength = math.distance(start, end);

            if (math.abs(headingDelta) <= PATH_ARC_THRESHOLD ||
                chordLength <= 0.0001f)
            {
                int straightCategory = gear < 0 ? 2 : 1;

                AppendPathLine(
                    straightCategory,
                    start,
                    end,
                    PATH_LINE_WIDTH,
                    0f
                );

                return;
            }

            bool isReverse = gear < 0;
            int arcCategory = isReverse ? 3 : 0;

            float halfAngleSine = math.sin(math.abs(headingDelta) * 0.5f);

            if (math.abs(halfAngleSine) <= 0.0001f)
            {
                AppendPathLine(
                    isReverse ? 2 : 1,
                    start,
                    end,
                    PATH_LINE_WIDTH,
                    0f
                );

                return;
            }

            float radius = chordLength / (2f * halfAngleSine);

            float2 leftNormal = new float2(
                -normalizedStartHeading.y,
                normalizedStartHeading.x
            );

            float2 center = start +
                leftNormal * (math.sign(headingDelta) * radius);

            float startAngle = math.atan2(
                start.y - center.y,
                start.x - center.x
            );

            int segmentCount = math.clamp(
                (int)math.ceil(
                    math.abs(headingDelta) *
                    PATH_ARC_SEGMENTS_PER_RADIAN
                ),
                3,
                16
            );

            float2 previousPoint = start;

            for (int i = 1; i <= segmentCount; i++)
            {
                float t = (float)i / segmentCount;
                float angle = startAngle + headingDelta * t;

                float2 nextPoint = center + new float2(
                    math.cos(angle),
                    math.sin(angle)
                ) * radius;

                if (isReverse)
                {
                    // Задний ход по дуге отображается двумя соседними цветными полосами.
                    AppendPathLine(
                        arcCategory,
                        previousPoint,
                        nextPoint,
                        PATH_LINE_WIDTH * 0.42f,
                        -PATH_LINE_WIDTH * 0.27f
                    );

                    AppendPathLine(
                        4,
                        previousPoint,
                        nextPoint,
                        PATH_LINE_WIDTH * 0.42f,
                        PATH_LINE_WIDTH * 0.27f
                    );
                }
                else
                {
                    AppendPathLine(
                        arcCategory,
                        previousPoint,
                        nextPoint,
                        PATH_LINE_WIDTH,
                        0f
                    );
                }

                previousPoint = nextPoint;
            }
        }

        private void AppendPathLine(
            int category,
            float2 start,
            float2 end,
            float width,
            float offset)
        {
            float2 direction = end - start;
            float lengthSq = math.lengthsq(direction);

            if (lengthSq <= 0.000001f)
                return;

            float2 perpendicular = math.normalizesafe(
                new float2(-direction.y, direction.x)
            );

            float2 centerOffset = perpendicular * offset;
            float2 halfWidth = perpendicular * (width * 0.5f);

            float2 a = start + centerOffset + halfWidth;
            float2 b = start + centerOffset - halfWidth;
            float2 c = end + centerOffset - halfWidth;
            float2 d = end + centerOffset + halfWidth;

            List<Vector3> vertices = _pathVertices[category];
            List<int> triangles = _pathTriangles[category];

            int vertexStart = vertices.Count;

            vertices.Add(new Vector3(a.x, a.y, PATH_PREVIEW_Z));
            vertices.Add(new Vector3(b.x, b.y, PATH_PREVIEW_Z));
            vertices.Add(new Vector3(c.x, c.y, PATH_PREVIEW_Z));
            vertices.Add(new Vector3(d.x, d.y, PATH_PREVIEW_Z));

            triangles.Add(vertexStart);
            triangles.Add(vertexStart + 1);
            triangles.Add(vertexStart + 2);

            triangles.Add(vertexStart);
            triangles.Add(vertexStart + 2);
            triangles.Add(vertexStart + 3);
        }

        private void UpdatePathPreviewMeshes()
        {
            for (int i = 0; i < _pathMeshes.Length; i++)
            {
                Mesh mesh = _pathMeshes[i];
                mesh.Clear();

                if (_pathVertices[i].Count == 0)
                    continue;

                mesh.SetVertices(_pathVertices[i]);
                mesh.SetTriangles(_pathTriangles[i], 0);
                mesh.RecalculateBounds();
            }
        }

        private void AddSelectionIndicator(float2 position)
        {
            if (_selectionInstanceCount >= MAX_SELECTED_INSTANCES)
            {
                if (!_capacityWarningShown)
                {
                    _capacityWarningShown = true;

                    UnityEngine.Debug.LogWarning(
                        "Достигнут лимит индикаторов выделения. " +
                        "Часть выбранных юнитов не получит кольцо."
                    );
                }

                return;
            }

            Vector3 worldPosition = new Vector3(
                position.x,
                position.y,
                SELECTION_RING_Z
            );

            _selectionMatrices[_selectionInstanceCount] =
                Matrix4x4.TRS(
                    worldPosition,
                    Quaternion.identity,
                    Vector3.one * SELECTION_CIRCLE_RADIUS
                );

            _selectionInstanceCount++;
        }

        private void AddFormationOverlay(
            UnitFormationGroup group,
            UnitFormationCombatState combatState,
            bool hasCombatState)
        {
            int memberCount = math.max(0, group.MemberCount);
            if (memberCount == 0)
                return;

            float2 min = new float2(float.MaxValue, float.MaxValue);
            float2 max = new float2(float.MinValue, float.MinValue);

            for (int slot = 0; slot < memberCount; slot++)
            {
                float2 slotPosition =
                    UnitFormationSlotUtility.CalculatePosition(group, slot);

                min = math.min(min, slotPosition);
                max = math.max(max, slotPosition);
            }

            float padding = math.max(0.28f, group.Spacing * 0.22f);

            min -= padding;
            max += padding;

            float2 bottomLeft = new float2(min.x, min.y);
            float2 bottomRight = new float2(max.x, min.y);
            float2 topRight = new float2(max.x, max.y);
            float2 topLeft = new float2(min.x, max.y);

            AppendLine(bottomLeft, bottomRight, FORMATION_LINE_WIDTH);
            AppendLine(bottomRight, topRight, FORMATION_LINE_WIDTH);
            AppendLine(topRight, topLeft, FORMATION_LINE_WIDTH);
            AppendLine(topLeft, bottomLeft, FORMATION_LINE_WIDTH);

            float2 forward = math.normalizesafe(
                group.Forward,
                new float2(0f, 1f)
            );

            float arrowLength = math.max(0.9f, group.Spacing * 0.9f);
            float2 arrowTip = group.CurrentPosition + forward * arrowLength;
            float2 arrowBase = group.CurrentPosition + forward * arrowLength * 0.68f;
            float2 right = new float2(forward.y, -forward.x);

            AppendLine(
                group.CurrentPosition,
                arrowTip,
                FORMATION_LINE_WIDTH * 1.25f
            );

            AppendLine(
                arrowTip,
                arrowBase + right * 0.22f,
                FORMATION_LINE_WIDTH * 1.25f
            );

            AppendLine(
                arrowTip,
                arrowBase - right * 0.22f,
                FORMATION_LINE_WIDTH * 1.25f
            );

            // Небольшой крест обозначает виртуальный центр группы.
            const float centerMarkSize = 0.18f;

            AppendLine(
                group.CurrentPosition + new float2(-centerMarkSize, 0f),
                group.CurrentPosition + new float2(centerMarkSize, 0f),
                FORMATION_LINE_WIDTH
            );

            AppendLine(
                group.CurrentPosition + new float2(0f, -centerMarkSize),
                group.CurrentPosition + new float2(0f, centerMarkSize),
                FORMATION_LINE_WIDTH
            );

            AddFormationDestinationOverlay(
                group,
                combatState,
                hasCombatState
            );

            _formationGroupCount++;
        }

        private void AddFormationDestinationOverlay(
            UnitFormationGroup group,
            UnitFormationCombatState combatState,
            bool hasCombatState)
        {
            if (group.IsMoving == 0)
                return;

            float2 destination = group.Destination;
            bool hasDestination = true;

            if (group.TacticalMode == UnitFormationTacticalMode.Assault &&
                hasCombatState)
            {
                if (combatState.HasTacticalDestination != 0)
                {
                    destination = combatState.TacticalDestination;
                }
                else if (combatState.IsSearching != 0 &&
                         combatState.HasSearchDestination != 0)
                {
                    destination = combatState.SearchDestination;
                }
                else if (combatState.IsSearching != 0)
                {
                    hasDestination = false;
                }
            }

            if (!hasDestination)
                return;

            float2 toDestination = destination - group.CurrentPosition;

            if (math.lengthsq(toDestination) <= 0.04f)
                return;

            // Линия показывает актуальный маршрут от центра группы.
            AppendLine(
                group.CurrentPosition,
                destination,
                FORMATION_LINE_WIDTH * 0.8f
            );

            // Ромб обозначает точку, к которой движется группа.
            const float markerSize = 0.32f;

            float2 top = destination + new float2(0f, markerSize);
            float2 right = destination + new float2(markerSize, 0f);
            float2 bottom = destination - new float2(0f, markerSize);
            float2 left = destination - new float2(markerSize, 0f);

            AppendLine(top, right, FORMATION_LINE_WIDTH * 1.4f);
            AppendLine(right, bottom, FORMATION_LINE_WIDTH * 1.4f);
            AppendLine(bottom, left, FORMATION_LINE_WIDTH * 1.4f);
            AppendLine(left, top, FORMATION_LINE_WIDTH * 1.4f);

            // Короткий крест в центре ромба улучшает читаемость маркера.
            const float centerSize = 0.09f;

            AppendLine(
                destination + new float2(-centerSize, 0f),
                destination + new float2(centerSize, 0f),
                FORMATION_LINE_WIDTH
            );

            AppendLine(
                destination + new float2(0f, -centerSize),
                destination + new float2(0f, centerSize),
                FORMATION_LINE_WIDTH
            );
        }

        private void AppendLine(float2 start, float2 end, float width)
        {
            float2 direction = end - start;
            float lengthSq = math.lengthsq(direction);

            if (lengthSq <= 0.000001f)
                return;

            float2 perpendicular =
                math.normalizesafe(new float2(-direction.y, direction.x))
                * (width * 0.5f);

            float2 a = start + perpendicular;
            float2 b = start - perpendicular;
            float2 c = end - perpendicular;
            float2 d = end + perpendicular;

            int vertexStart = _formationVertices.Count;

            _formationVertices.Add(new Vector3(a.x, a.y, FORMATION_OVERLAY_Z));
            _formationVertices.Add(new Vector3(b.x, b.y, FORMATION_OVERLAY_Z));
            _formationVertices.Add(new Vector3(c.x, c.y, FORMATION_OVERLAY_Z));
            _formationVertices.Add(new Vector3(d.x, d.y, FORMATION_OVERLAY_Z));

            _formationTriangles.Add(vertexStart);
            _formationTriangles.Add(vertexStart + 1);
            _formationTriangles.Add(vertexStart + 2);

            _formationTriangles.Add(vertexStart);
            _formationTriangles.Add(vertexStart + 2);
            _formationTriangles.Add(vertexStart + 3);
        }

        private void UpdateFormationOverlayMesh()
        {
            _formationOverlayMesh.Clear();

            if (_formationVertices.Count == 0)
                return;

            _formationOverlayMesh.SetVertices(_formationVertices);
            _formationOverlayMesh.SetTriangles(_formationTriangles, 0);
            _formationOverlayMesh.RecalculateBounds();
        }

        private void DrawSelectionIndicators()
        {
            if (_selectionInstanceCount > 0 && _selectionRingMesh != null)
            {
                int offset = 0;

                while (offset < _selectionInstanceCount)
                {
                    int batchCount = math.min(
                        MAX_BATCH_SIZE,
                        _selectionInstanceCount - offset
                    );

                    System.Array.Copy(
                        _selectionMatrices,
                        offset,
                        _batchMatrices,
                        0,
                        batchCount
                    );

                    Graphics.DrawMeshInstanced(
                        _selectionRingMesh,
                        0,
                        _selectionMaterial,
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

            if (_formationGroupCount > 0 &&
                _formationOverlayMesh != null &&
                _formationMaterial != null)
            {
                Graphics.DrawMesh(
                    _formationOverlayMesh,
                    Matrix4x4.identity,
                    _formationMaterial,
                    gameObject.layer
                );
            }

            for (int i = 0; i < _pathMeshes.Length; i++)
            {
                if (_pathVertices[i].Count == 0 ||
                    _pathMeshes[i] == null ||
                    _pathMaterials[i] == null)
                {
                    continue;
                }

                Graphics.DrawMesh(
                    _pathMeshes[i],
                    Matrix4x4.identity,
                    _pathMaterials[i],
                    gameObject.layer
                );
            }
        }

        private static Mesh CreateSelectionRingMesh()
        {
            List<Vector3> vertices = new List<Vector3>(CIRCLE_SEGMENTS * 4);
            List<int> triangles = new List<int>(CIRCLE_SEGMENTS * 6);

            const float outerRadius = 1f;
            const float innerRadius = 0.91f;

            for (int i = 0; i < CIRCLE_SEGMENTS; i++)
            {
                float angleA = math.PI * 2f * i / CIRCLE_SEGMENTS;
                float angleB = math.PI * 2f * (i + 1) / CIRCLE_SEGMENTS;

                int start = vertices.Count;

                vertices.Add(new Vector3(
                    math.cos(angleA) * outerRadius,
                    math.sin(angleA) * outerRadius,
                    0f
                ));

                vertices.Add(new Vector3(
                    math.cos(angleA) * innerRadius,
                    math.sin(angleA) * innerRadius,
                    0f
                ));

                vertices.Add(new Vector3(
                    math.cos(angleB) * innerRadius,
                    math.sin(angleB) * innerRadius,
                    0f
                ));

                vertices.Add(new Vector3(
                    math.cos(angleB) * outerRadius,
                    math.sin(angleB) * outerRadius,
                    0f
                ));

                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);

                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            Mesh mesh = new Mesh
            {
                name = "Кольцо выделения юнита"
            };

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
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

            if (material.HasProperty("_Cull"))
                material.SetInt("_Cull", (int)CullMode.Off);

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);

            return material;
        }

        private void OnGUI()
        {
            if (!_queryCreated)
                return;

            GUILayout.BeginArea(
                new Rect(15f, 15f, 300f, 250f),
                GUI.skin.box
            );

            GUILayout.Label("УПРАВЛЕНИЕ АРМИЕЙ");

            GUILayout.Space(8f);

            GUILayout.Label(
                "Выбрано юнитов: " + _selectedCount
            );

            if (_selectedCount == 0)
            {
                GUILayout.Space(8f);
                GUILayout.Label("Нет выбранных юнитов.");

                GUILayout.EndArea();
                return;
            }

            GUILayout.Space(8f);

            if (_selectedCount == 1 && _hasSingleUnit)
            {
                string teamName =
                    _singleTeam == 0 ? "Синие" : "Красные";

                GUILayout.Label("Команда: " + teamName);

                GUILayout.Label(
                    "Здоровье: " +
                    _singleHealth.ToString("F0") +
                    " / " +
                    _singleMaxHealth.ToString("F0")
                );

                GUILayout.Label(
                    "Урон: " + _singleDamage.ToString("F1")
                );

                GUILayout.Label(
                    "Дальность: " + _singleRange.ToString("F1")
                );

                GUILayout.Label(
                    "Перезарядка: " +
                    _singleReload.ToString("F2") +
                    " сек."
                );
            }
            else
            {
                GUILayout.Label("Состав группы:");

                GUILayout.Label("Синие: " + _blueCount);
                GUILayout.Label("Красные: " + _redCount);

                GUILayout.Label(
                    "Сформированных групп: " + _formationGroupCount
                );

                GUILayout.Space(5f);

                GUILayout.Label(
                    "Суммарное здоровье: " +
                    _totalHealth.ToString("F0") +
                    " / " +
                    _totalMaxHealth.ToString("F0")
                );
            }

            GUILayout.EndArea();
        }

        private void OnDestroy()
        {
            if (_queryCreated &&
                _world != null &&
                _world.IsCreated)
            {
                _unitQuery.Dispose();
                _queryCreated = false;
            }

            if (_selectionRingMesh != null)
                Destroy(_selectionRingMesh);

            if (_formationOverlayMesh != null)
                Destroy(_formationOverlayMesh);

            if (_selectionMaterial != null)
                Destroy(_selectionMaterial);

            if (_formationMaterial != null)
                Destroy(_formationMaterial);

            for (int i = 0; i < _pathMeshes.Length; i++)
            {
                if (_pathMeshes[i] != null)
                    Destroy(_pathMeshes[i]);

                if (_pathMaterials[i] != null)
                    Destroy(_pathMaterials[i]);
            }
        }
    }
}
