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
        private const float WAYPOINT_MARKER_Z = -0.025f;
        private const float MOVEMENT_DEBUG_Z = -0.09f;
        private const float MOVEMENT_DEBUG_LINE_WIDTH = 0.045f;
        private const float MOVEMENT_DEBUG_ARROW_LENGTH = 0.28f;
        private const float MOVEMENT_DEBUG_ARROW_WIDTH = 0.14f;
        private const float WAYPOINT_MARKER_RADIUS = 0.14f;
        private const float CURRENT_WAYPOINT_MARKER_RADIUS = 0.23f;
        private const float WAYPOINT_MARKER_THICKNESS = 0.055f;
        private const int WAYPOINT_MARKER_SEGMENTS = 16;
        private const int CIRCLE_SEGMENTS = 48;
        private const int MAX_SELECTED_INSTANCES = 4096;
        private const int MAX_BATCH_SIZE = 1023;

        private static readonly Color SELECTION_COLOR =
            new Color(0.12f, 0.82f, 1f, 1f);

        private static readonly Color FORMATION_COLOR =
            new Color(1f, 0.78f, 0.18f, 1f);

        private static readonly Color WAYPOINT_COLOR =
            new Color(1f, 0.92f, 0.42f, 1f);

        private static readonly Color CURRENT_WAYPOINT_COLOR =
            new Color(0.1f, 0.9f, 1f, 1f);

        private static readonly Color[] MOVEMENT_DEBUG_COLORS =
        {
            new Color(0.1f, 0.85f, 1f, 1f),
            new Color(0.2f, 1f, 0.35f, 1f),
            new Color(1f, 0.72f, 0.12f, 1f)
        };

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

        private readonly List<Vector3> _waypointVertices =
            new List<Vector3>(256);

        private readonly List<int> _waypointTriangles =
            new List<int>(768);

        private readonly List<Vector3> _currentWaypointVertices =
            new List<Vector3>(32);

        private readonly List<int> _currentWaypointTriangles =
            new List<int>(96);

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

        private readonly List<Vector3>[] _movementDebugVertices =
        {
            new List<Vector3>(32),
            new List<Vector3>(32),
            new List<Vector3>(64)
        };

        private readonly List<int>[] _movementDebugTriangles =
        {
            new List<int>(48),
            new List<int>(48),
            new List<int>(96)
        };

        private readonly Mesh[] _pathMeshes = new Mesh[5];
        private readonly Material[] _pathMaterials = new Material[5];
        private readonly Mesh[] _movementDebugMeshes = new Mesh[3];
        private readonly Material[] _movementDebugMaterials = new Material[3];

        private Mesh _waypointMesh;
        private Mesh _currentWaypointMesh;
        private Material _waypointMaterial;
        private Material _currentWaypointMaterial;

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
        private Entity _singleSelectedEntity = Entity.Null;

        private bool _singleHasMovementDebug;
        private UnitMovementType _singleMovementType;
        private float _singleCurrentSpeed;
        private float _singleAngularVelocity;
        private float _singleSteeringAngle;
        private float _singleDestinationDistance;
        private float _singleHeadingError;
        private bool _singleHasMoveOrder;
        private UnitMovementPlanStatus _singlePlanStatus;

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
                ComponentType.ReadOnly<UnitWeaponState>(),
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

            _waypointMesh = new Mesh
            {
                name = "Точки маршрута колёсной техники",
                indexFormat = IndexFormat.UInt32
            };

            _currentWaypointMesh = new Mesh
            {
                name = "Текущая точка маршрута колёсной техники",
                indexFormat = IndexFormat.UInt32
            };

            _waypointMaterial = CreateMaterial(
                WAYPOINT_COLOR,
                "Материал точек маршрута"
            );

            _currentWaypointMaterial = CreateMaterial(
                CURRENT_WAYPOINT_COLOR,
                "Материал текущей точки маршрута"
            );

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

            for (int i = 0; i < _movementDebugMeshes.Length; i++)
            {
                _movementDebugMeshes[i] = new Mesh
                {
                    name = "Отладка движения " + i,
                    indexFormat = IndexFormat.UInt32
                };

                _movementDebugMaterials[i] = CreateMaterial(
                    MOVEMENT_DEBUG_COLORS[i],
                    "Материал отладки движения " + i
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

            bool movementDebugMaterialsCreated = true;

            for (int i = 0; i < _movementDebugMaterials.Length; i++)
            {
                if (_movementDebugMaterials[i] == null)
                    movementDebugMaterialsCreated = false;
            }

            if (_selectionMaterial == null ||
                _formationMaterial == null ||
                _waypointMaterial == null ||
                _currentWaypointMaterial == null ||
                !pathMaterialsCreated ||
                !movementDebugMaterialsCreated)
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
            _singleSelectedEntity = Entity.Null;
            _singleHasMovementDebug = false;

            _formationVertices.Clear();
            _formationTriangles.Clear();
            _processedFormationGroups.Clear();

            for (int i = 0; i < _pathVertices.Length; i++)
            {
                _pathVertices[i].Clear();
                _pathTriangles[i].Clear();
            }

            for (int i = 0; i < _movementDebugVertices.Length; i++)
            {
                _movementDebugVertices[i].Clear();
                _movementDebugTriangles[i].Clear();
            }

            _waypointVertices.Clear();
            _waypointTriangles.Clear();
            _currentWaypointVertices.Clear();
            _currentWaypointTriangles.Clear();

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

                DynamicBuffer<UnitWeaponState> weapons =
                    _entityManager.GetBuffer<UnitWeaponState>(entity, true);

                float totalDamage = 0f;
                float maximumRange = 0f;
                float fastestReload = float.MaxValue;

                // Для нескольких установок показываем суммарный урон залпа,
                // наибольшую дальность и минимальное время перезарядки.
                for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
                {
                    UnitWeaponState weapon = weapons[weaponIndex];
                    totalDamage += weapon.Damage;
                    maximumRange = math.max(maximumRange, weapon.Range);
                    fastestReload = math.min(fastestReload, weapon.ReloadTime);
                }

                if (fastestReload == float.MaxValue)
                    fastestReload = 0f;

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
                    _singleSelectedEntity = entity;
                    selectedEntity = entity;

                    _singleHealth = health.Current;
                    _singleMaxHealth = health.Max;

                    _singleDamage = totalDamage;
                    _singleRange = maximumRange;
                    _singleReload = fastestReload;

                    _singleTeam = team.Value;

                    CaptureSingleUnitMovementDebug(entity);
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

                AddFormationOverlay(group);
            }

            if (_selectedCount == 1 && selectedEntity != Entity.Null)
            {
                AddSelectedMovementPath(selectedEntity);
                AddSelectedMovementDebug(selectedEntity);
            }

            UpdateFormationOverlayMesh();
            UpdatePathPreviewMeshes();
            UpdateWaypointMeshes();
            UpdateMovementDebugMeshes();
        }

        private void CaptureSingleUnitMovementDebug(Entity entity)
        {
            if (!_entityManager.HasComponent<UnitMovementConfiguration>(entity) ||
                !_entityManager.HasComponent<UnitMovementState>(entity) ||
                !_entityManager.HasComponent<UnitMovement>(entity))
            {
                return;
            }

            UnitMovementConfiguration configuration =
                _entityManager.GetComponentData<UnitMovementConfiguration>(entity);

            UnitMovementState movementState =
                _entityManager.GetComponentData<UnitMovementState>(entity);

            _singleHasMovementDebug = true;
            _singleMovementType = configuration.Type;
            _singleCurrentSpeed = movementState.CurrentSpeed;
            _singleAngularVelocity = math.degrees(movementState.AngularVelocity);
            _singleSteeringAngle = math.degrees(movementState.SteeringAngle);
            _singleHasMoveOrder = false;
            _singleDestinationDistance = 0f;
            _singleHeadingError = 0f;

            if (_entityManager.HasComponent<UnitPlayerOrder>(entity))
            {
                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                _singleHasMoveOrder = order.HasMoveOrder != 0;

                if (_singleHasMoveOrder)
                {
                    UnitPosition position =
                        _entityManager.GetComponentData<UnitPosition>(entity);

                    float2 toDestination = order.Destination - position.Value;
                    _singleDestinationDistance = math.length(toDestination);

                    float2 heading = math.normalizesafe(
                        movementState.Heading,
                        new float2(1f, 0f)
                    );

                    float2 desiredDirection = math.normalizesafe(
                        toDestination,
                        heading
                    );

                    float signedAngle = math.atan2(
                        heading.x * desiredDirection.y -
                        heading.y * desiredDirection.x,
                        math.dot(heading, desiredDirection)
                    );

                    _singleHeadingError = math.degrees(signedAngle);
                }
            }

            _singlePlanStatus = UnitMovementPlanStatus.Idle;

            if (_entityManager.HasComponent<UnitMovementPlanState>(entity))
            {
                UnitMovementPlanState planState =
                    _entityManager.GetComponentData<UnitMovementPlanState>(entity);

                _singlePlanStatus = planState.Status;
            }
        }

        private void AddSelectedMovementDebug(Entity entity)
        {
            if (!_entityManager.HasComponent<UnitMovementConfiguration>(entity) ||
                !_entityManager.HasComponent<UnitMovementState>(entity) ||
                !_entityManager.HasComponent<UnitMovement>(entity))
            {
                return;
            }

            UnitPosition unitPosition =
                _entityManager.GetComponentData<UnitPosition>(entity);

            UnitMovementState movementState =
                _entityManager.GetComponentData<UnitMovementState>(entity);

            UnitMovement movement =
                _entityManager.GetComponentData<UnitMovement>(entity);

            UnitMovementConfiguration configuration =
                _entityManager.GetComponentData<UnitMovementConfiguration>(entity);

            float2 position = unitPosition.Value;
            float2 heading = math.normalizesafe(
                movementState.Heading,
                new float2(1f, 0f)
            );

            // Голубая стрелка показывает фактический курс корпуса.
            AppendMovementDebugArrow(
                0,
                position,
                position + heading * 2f,
                MOVEMENT_DEBUG_LINE_WIDTH,
                MOVEMENT_DEBUG_ARROW_LENGTH,
                MOVEMENT_DEBUG_ARROW_WIDTH
            );

            // Зелёная стрелка показывает фактическое направление перемещения.
            if (movement.Speed > 0.05f &&
                math.lengthsq(movement.Direction) > 0.0001f)
            {
                float2 movementDirection = math.normalizesafe(
                    movement.Direction,
                    heading
                );

                AppendMovementDebugArrow(
                    1,
                    position,
                    position + movementDirection * 1.55f,
                    MOVEMENT_DEBUG_LINE_WIDTH,
                    MOVEMENT_DEBUG_ARROW_LENGTH * 0.85f,
                    MOVEMENT_DEBUG_ARROW_WIDTH * 0.85f
                );
            }

            if (!_entityManager.HasComponent<UnitPlayerOrder>(entity))
                return;

            UnitPlayerOrder order =
                _entityManager.GetComponentData<UnitPlayerOrder>(entity);

            if (order.HasMoveOrder == 0)
                return;

            float2 toDestination = order.Destination - position;

            if (math.lengthsq(toDestination) <= 0.01f)
                return;

            bool hasCompletedWheeledPlan =
                configuration.Type == UnitMovementType.Wheeled &&
                _entityManager.HasComponent<UnitMovementPlanState>(entity) &&
                _entityManager.GetComponentData<UnitMovementPlanState>(entity).Status ==
                UnitMovementPlanStatus.Planned &&
                _entityManager.GetBuffer<UnitMovementWaypoint>(entity, true).Length > 0;

            // Для колёсной машины готовый маршрут уже показывает точную траекторию.
            // Прямая линия к цели в этом случае только мешала бы её читать.
            if (!hasCompletedWheeledPlan)
            {
                AppendMovementDebugArrow(
                    2,
                    position,
                    order.Destination,
                    MOVEMENT_DEBUG_LINE_WIDTH * 0.7f,
                    MOVEMENT_DEBUG_ARROW_LENGTH,
                    MOVEMENT_DEBUG_ARROW_WIDTH
                );
            }

            // Для прямолинейных моделей отдельно отмечаем точку назначения.
            if (configuration.Type != UnitMovementType.Wheeled)
                AddWaypointMarker(order.Destination, false);
        }

        private void AppendMovementDebugArrow(
            int category,
            float2 start,
            float2 end,
            float width,
            float arrowLength,
            float arrowWidth)
        {
            float2 direction = end - start;
            float lengthSq = math.lengthsq(direction);

            if (lengthSq <= 0.000001f)
                return;

            arrowLength = math.min(
                arrowLength,
                math.sqrt(lengthSq) * 0.45f
            );

            float2 normalizedDirection = math.normalizesafe(direction);
            float2 perpendicular = new float2(
                -normalizedDirection.y,
                normalizedDirection.x
            );

            float2 arrowBase = end - normalizedDirection * arrowLength;

            AppendMovementDebugLine(category, start, end, width);
            AppendMovementDebugLine(
                category,
                end,
                arrowBase + perpendicular * arrowWidth,
                width
            );

            AppendMovementDebugLine(
                category,
                end,
                arrowBase - perpendicular * arrowWidth,
                width
            );
        }

        private void AppendMovementDebugLine(
            int category,
            float2 start,
            float2 end,
            float width)
        {
            float2 direction = end - start;
            float lengthSq = math.lengthsq(direction);

            if (lengthSq <= 0.000001f)
                return;

            float2 perpendicular = math.normalizesafe(
                new float2(-direction.y, direction.x)
            );

            float2 halfWidth = perpendicular * (width * 0.5f);

            float2 a = start + halfWidth;
            float2 b = start - halfWidth;
            float2 c = end - halfWidth;
            float2 d = end + halfWidth;

            List<Vector3> vertices = _movementDebugVertices[category];
            List<int> triangles = _movementDebugTriangles[category];

            int vertexStart = vertices.Count;

            vertices.Add(new Vector3(a.x, a.y, MOVEMENT_DEBUG_Z));
            vertices.Add(new Vector3(b.x, b.y, MOVEMENT_DEBUG_Z));
            vertices.Add(new Vector3(c.x, c.y, MOVEMENT_DEBUG_Z));
            vertices.Add(new Vector3(d.x, d.y, MOVEMENT_DEBUG_Z));

            triangles.Add(vertexStart);
            triangles.Add(vertexStart + 1);
            triangles.Add(vertexStart + 2);

            triangles.Add(vertexStart);
            triangles.Add(vertexStart + 2);
            triangles.Add(vertexStart + 3);
        }

        private void UpdateMovementDebugMeshes()
        {
            for (int i = 0; i < _movementDebugMeshes.Length; i++)
            {
                Mesh mesh = _movementDebugMeshes[i];
                mesh.Clear();

                if (_movementDebugVertices[i].Count == 0)
                    continue;

                mesh.SetVertices(_movementDebugVertices[i]);
                mesh.SetTriangles(_movementDebugTriangles[i], 0);
                mesh.RecalculateBounds();
            }
        }

        private void AddSelectedMovementPath(Entity entity)
        {
            if (!_entityManager.HasComponent<UnitMovementPlanState>(entity) ||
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

            float wheelBase = math.max(0.001f, configuration.WheelBase);
            float stepLength = math.clamp(wheelBase * 0.35f, 0.5f, 0.85f);
            float stepDistance = stepLength / 4f;

            float2 position = planState.StartPosition;
            float2 heading = math.normalizesafe(
                planState.StartHeading,
                new float2(1f, 0f)
            );

            for (int i = 0; i < waypoints.Length; i++)
            {
                UnitMovementWaypoint waypoint = waypoints[i];
                int gear = waypoint.Gear < 0 ? -1 : 1;

                float yawPerStep = gear * stepDistance *
                    math.tan(waypoint.SteeringAngle) / wheelBase;

                int category = math.abs(waypoint.SteeringAngle) <= 0.0001f
                    ? (gear < 0 ? 2 : 1)
                    : (gear < 0 ? 3 : 0);

                for (int substep = 0; substep < 4; substep++)
                {
                    float halfYaw = yawPerStep * 0.5f;
                    float sineHalf = math.sin(halfYaw);
                    float cosineHalf = math.cos(halfYaw);

                    float2 middleHeading = new float2(
                        heading.x * cosineHalf - heading.y * sineHalf,
                        heading.x * sineHalf + heading.y * cosineHalf
                    );

                    float2 nextPosition =
                        position + middleHeading * (gear * stepDistance);

                    if (gear < 0 && category == 3)
                    {
                        // Задняя дуга состоит из красной и жёлтой параллельных полос.
                        AppendPathLine(
                            3,
                            position,
                            nextPosition,
                            PATH_LINE_WIDTH * 0.42f,
                            -PATH_LINE_WIDTH * 0.27f
                        );

                        AppendPathLine(
                            4,
                            position,
                            nextPosition,
                            PATH_LINE_WIDTH * 0.42f,
                            PATH_LINE_WIDTH * 0.27f
                        );
                    }
                    else
                    {
                        AppendPathLine(
                            category,
                            position,
                            nextPosition,
                            PATH_LINE_WIDTH,
                            0f
                        );
                    }

                    position = nextPosition;

                    float sine = math.sin(yawPerStep);
                    float cosine = math.cos(yawPerStep);

                    heading = math.normalizesafe(
                        new float2(
                            heading.x * cosine - heading.y * sine,
                            heading.x * sine + heading.y * cosine
                        ),
                        heading
                    );
                }

                // Сохраняем точную конечную позу узла поиска для следующего примитива.
                position = waypoint.Position;
                heading = math.normalizesafe(waypoint.Heading, heading);

                AddWaypointMarker(
                    waypoint.Position,
                    i == planState.CurrentWaypointIndex
                );
            }
        }

        private void AddWaypointMarker(float2 position, bool isCurrent)
        {
            float radius = isCurrent
                ? CURRENT_WAYPOINT_MARKER_RADIUS
                : WAYPOINT_MARKER_RADIUS;

            List<Vector3> vertices = isCurrent
                ? _currentWaypointVertices
                : _waypointVertices;

            List<int> triangles = isCurrent
                ? _currentWaypointTriangles
                : _waypointTriangles;

            int vertexStart = vertices.Count;

            for (int i = 0; i < WAYPOINT_MARKER_SEGMENTS; i++)
            {
                float angleA = math.PI * 2f * i / WAYPOINT_MARKER_SEGMENTS;
                float angleB = math.PI * 2f * (i + 1) / WAYPOINT_MARKER_SEGMENTS;

                float innerRadius = math.max(
                    0f,
                    radius - WAYPOINT_MARKER_THICKNESS
                );

                vertices.Add(new Vector3(
                    position.x + math.cos(angleA) * radius,
                    position.y + math.sin(angleA) * radius,
                    WAYPOINT_MARKER_Z
                ));

                vertices.Add(new Vector3(
                    position.x + math.cos(angleA) * innerRadius,
                    position.y + math.sin(angleA) * innerRadius,
                    WAYPOINT_MARKER_Z
                ));

                vertices.Add(new Vector3(
                    position.x + math.cos(angleB) * innerRadius,
                    position.y + math.sin(angleB) * innerRadius,
                    WAYPOINT_MARKER_Z
                ));

                vertices.Add(new Vector3(
                    position.x + math.cos(angleB) * radius,
                    position.y + math.sin(angleB) * radius,
                    WAYPOINT_MARKER_Z
                ));

                int start = vertexStart + i * 4;

                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);

                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }
        }

        private void UpdateWaypointMeshes()
        {
            _waypointMesh.Clear();

            if (_waypointVertices.Count > 0)
            {
                _waypointMesh.SetVertices(_waypointVertices);
                _waypointMesh.SetTriangles(_waypointTriangles, 0);
                _waypointMesh.RecalculateBounds();
            }

            _currentWaypointMesh.Clear();

            if (_currentWaypointVertices.Count > 0)
            {
                _currentWaypointMesh.SetVertices(_currentWaypointVertices);
                _currentWaypointMesh.SetTriangles(_currentWaypointTriangles, 0);
                _currentWaypointMesh.RecalculateBounds();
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

        private void AddFormationOverlay(UnitFormationGroup group)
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

            AddFormationDestinationOverlay(group);

            _formationGroupCount++;
        }

        private void AddFormationDestinationOverlay(UnitFormationGroup group)
        {
            if (group.IsMoving == 0)
                return;

            float2 destination = group.Destination;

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

            for (int i = 0; i < _movementDebugMeshes.Length; i++)
            {
                if (_movementDebugVertices[i].Count == 0 ||
                    _movementDebugMeshes[i] == null ||
                    _movementDebugMaterials[i] == null)
                {
                    continue;
                }

                Graphics.DrawMesh(
                    _movementDebugMeshes[i],
                    Matrix4x4.identity,
                    _movementDebugMaterials[i],
                    gameObject.layer
                );
            }

            if (_waypointVertices.Count > 0 &&
                _waypointMesh != null &&
                _waypointMaterial != null)
            {
                Graphics.DrawMesh(
                    _waypointMesh,
                    Matrix4x4.identity,
                    _waypointMaterial,
                    gameObject.layer
                );
            }

            if (_currentWaypointVertices.Count > 0 &&
                _currentWaypointMesh != null &&
                _currentWaypointMaterial != null)
            {
                Graphics.DrawMesh(
                    _currentWaypointMesh,
                    Matrix4x4.identity,
                    _currentWaypointMaterial,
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
                new Rect(15f, 15f, 360f, 560f),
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

                DrawAmmoControls();

                if (_singleHasMovementDebug)
                {
                    GUILayout.Space(8f);
                    GUILayout.Label("ОТЛАДКА ПЕРЕДВИЖЕНИЯ");

                    GUILayout.Label(
                        "Модель: " + GetMovementTypeName(_singleMovementType)
                    );

                    GUILayout.Label(
                        "Скорость: " + _singleCurrentSpeed.ToString("F2") +
                        " ед./с. " +
                        (_singleCurrentSpeed < -0.01f ? "(задний ход)" : "")
                    );

                    GUILayout.Label(
                        "Угловая скорость: " +
                        _singleAngularVelocity.ToString("F1") +
                        " град/с"
                    );

                    if (_singleMovementType == UnitMovementType.Wheeled)
                    {
                        GUILayout.Label(
                            "Угол руления: " +
                            _singleSteeringAngle.ToString("F1") +
                            " град"
                        );

                        GUILayout.Label(
                            "Состояние маршрута: " + _singlePlanStatus
                        );
                    }

                    if (_singleHasMoveOrder)
                    {
                        GUILayout.Label(
                            "Угол до цели: " +
                            _singleHeadingError.ToString("F1") +
                            " град"
                        );

                        GUILayout.Label(
                            "До цели: " +
                            _singleDestinationDistance.ToString("F2") +
                            " ед."
                        );
                    }

                    GUILayout.Space(4f);
                    GUILayout.Label("Голубой — курс корпуса");
                    GUILayout.Label("Зелёный — фактическое движение");
                    GUILayout.Label("Жёлтый — направление приказа");
                }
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

        private void DrawAmmoControls()
        {
            if (_singleSelectedEntity == Entity.Null ||
                !_entityManager.Exists(_singleSelectedEntity) ||
                !_entityManager.HasBuffer<UnitWeaponState>(_singleSelectedEntity) ||
                !_entityManager.HasBuffer<UnitWeaponAmmoState>(_singleSelectedEntity))
                return;

            DynamicBuffer<UnitWeaponState> weapons =
                _entityManager.GetBuffer<UnitWeaponState>(_singleSelectedEntity);
            DynamicBuffer<UnitWeaponAmmoState> ammoStates =
                _entityManager.GetBuffer<UnitWeaponAmmoState>(_singleSelectedEntity);

            GUILayout.Space(8f);
            GUILayout.Label("БОЕКОМПЛЕКТ");

            for (int weaponIndex = 0; weaponIndex < weapons.Length; weaponIndex++)
            {
                UnitWeaponState weapon = weapons[weaponIndex];
                if (weapon.AmmoCount <= 0)
                    continue;

                GUILayout.Label("Орудие " + (weaponIndex + 1));

                int totalRounds = 0;
                bool unlimitedAmmo = false;
                int ammoStart = math.max(0, weapon.AmmoStartIndex);
                int ammoEnd = math.min(ammoStates.Length, ammoStart + math.max(0, weapon.AmmoCount));
                for (int stockIndex = ammoStart; stockIndex < ammoEnd; stockIndex++)
                {
                    int roundsRemaining = ammoStates[stockIndex].RoundsRemaining;
                    if (roundsRemaining < 0)
                        unlimitedAmmo = true;
                    else
                        totalRounds += roundsRemaining;
                }

                string capacityText = weapon.AmmoCapacity > 0
                    ? " / " + weapon.AmmoCapacity
                    : string.Empty;
                GUILayout.Label("Остаток: " + (unlimitedAmmo ? "∞" : totalRounds.ToString()) + capacityText);
                string selectedName = weapon.ManualAmmoIndex < 0
                    ? "Автоматический выбор"
                    : GetAmmoDisplayName(ammoStates, weapon.ManualAmmoIndex);
                GUILayout.Label("Режим: " + selectedName);

                if (GUILayout.Button("Автоматический выбор"))
                {
                    weapon.ManualAmmoIndex = -1;
                    weapons[weaponIndex] = weapon;
                }

                int start = math.max(0, weapon.AmmoStartIndex);
                int end = math.min(ammoStates.Length, start + math.max(0, weapon.AmmoCount));
                for (int ammoIndex = start; ammoIndex < end; ammoIndex++)
                {
                    UnitWeaponAmmoState ammo = ammoStates[ammoIndex];
                    string rounds = ammo.RoundsRemaining < 0
                        ? "∞"
                        : ammo.RoundsRemaining.ToString();
                    string label = ammo.AmmoId.ToString() + " — " + rounds + " шт.";

                    if (GUILayout.Button(label))
                    {
                        weapon.ManualAmmoIndex = ammoIndex;
                        weapons[weaponIndex] = weapon;
                    }
                }
            }
        }

        private static string GetAmmoDisplayName(
            DynamicBuffer<UnitWeaponAmmoState> ammoStates,
            int ammoIndex)
        {
            if (ammoIndex < 0 || ammoIndex >= ammoStates.Length)
                return "Боеприпас недоступен";

            UnitWeaponAmmoState ammo = ammoStates[ammoIndex];
            string name = ammo.AmmoId.ToString();
            return ammo.RoundsRemaining == 0
                ? name + " (пусто, авто-подбор)"
                : name;
        }

        private static string GetMovementTypeName(UnitMovementType type)
        {
            switch (type)
            {
                case UnitMovementType.Tracked:
                    return "Гусеничная";

                case UnitMovementType.Wheeled:
                    return "Колёсная";

                case UnitMovementType.Infantry:
                    return "Пехота";

                default:
                    return "Неизвестная";
            }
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

            if (_waypointMesh != null)
                Destroy(_waypointMesh);

            if (_currentWaypointMesh != null)
                Destroy(_currentWaypointMesh);

            if (_waypointMaterial != null)
                Destroy(_waypointMaterial);

            if (_currentWaypointMaterial != null)
                Destroy(_currentWaypointMaterial);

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

            for (int i = 0; i < _movementDebugMeshes.Length; i++)
            {
                if (_movementDebugMeshes[i] != null)
                    Destroy(_movementDebugMeshes[i]);

                if (_movementDebugMaterials[i] != null)
                    Destroy(_movementDebugMaterials[i]);
            }
        }
    }
}
