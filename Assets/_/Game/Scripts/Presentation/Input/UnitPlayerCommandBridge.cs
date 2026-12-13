using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

using ModernWarfareRTS.Presentation.Testing;

namespace ModernWarfareRTS.Simulation.Units
{
    public sealed class UnitPlayerCommandBridge : MonoBehaviour
    {
        private const float SELECTION_RADIUS = 1.5f;
        private const float FORMATION_SPACING = 1.5f;
        private const float DRAG_THRESHOLD = 8f;

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private Camera _camera;
        private World _world;

        private bool _queryCreated;
        private bool _isDragging;

        private UnitFormationType _selectedFormationType =
            UnitFormationType.Rectangle;

        private UnitFormationTacticalMode _selectedTacticalMode =
            UnitFormationTacticalMode.Assault;

        private Vector2 _dragStart;
        private Vector2 _dragCurrent;

        private void Start()
        {
            _camera = Camera.main;

            if (_camera == null)
            {
                UnityEngine.Debug.LogError(
                    "Не найдена основная камера. Назначьте камере тег MainCamera."
                );

                enabled = false;
                return;
            }

            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError("Не найден активный ECS World.");

                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;

            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitTeam>(),
                ComponentType.ReadWrite<UnitPlayerOrder>(),
                ComponentType.ReadWrite<UnitAttackTargetOrder>()
            );

            _queryCreated = true;
        }

        private void Update()
        {
            if (Mouse.current == null || !_queryCreated)
                return;

            if (UnitTestLabController.IsPointerOverPanel(
                Mouse.current.position.ReadValue()
            ))
            {
                return;
            }

            HandleSelectionInput();
            HandleFormationTypeInput();
            HandleTacticalModeInput();

            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                if (Keyboard.current != null &&
                    Keyboard.current.fKey.isPressed)
                {
                    IssueFocusFireOrder();
                }
                else
                {
                    IssueMoveOrder();
                }
            }
        }

        private void HandleFormationTypeInput()
        {
            if (Keyboard.current == null)
                return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame)
            {
                _selectedFormationType = UnitFormationType.Rectangle;
            }
            else if (Keyboard.current.digit2Key.wasPressedThisFrame)
            {
                _selectedFormationType = UnitFormationType.Line;
            }
            else if (Keyboard.current.digit3Key.wasPressedThisFrame)
            {
                _selectedFormationType = UnitFormationType.Column;
            }
        }

        private void HandleTacticalModeInput()
        {
            if (Keyboard.current == null)
                return;

            if (Keyboard.current.digit4Key.wasPressedThisFrame)
            {
                _selectedTacticalMode = UnitFormationTacticalMode.Assault;
            }
            else if (Keyboard.current.digit5Key.wasPressedThisFrame)
            {
                _selectedTacticalMode = UnitFormationTacticalMode.Defend;
            }
            else if (Keyboard.current.digit6Key.wasPressedThisFrame)
            {
                _selectedTacticalMode = UnitFormationTacticalMode.HoldPosition;
            }
            else if (Keyboard.current.digit7Key.wasPressedThisFrame)
            {
                _selectedTacticalMode = UnitFormationTacticalMode.Withdraw;
            }
            else
            {
                return;
            }

            ApplyTacticalModeToSelectedGroups();
        }

        private void ApplyTacticalModeToSelectedGroups()
        {
            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            int updatedGroups = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity unitEntity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(unitEntity);

                if (order.IsSelected == 0 ||
                    !_entityManager.HasComponent<UnitFormationMember>(unitEntity))
                {
                    continue;
                }

                UnitFormationMember member =
                    _entityManager.GetComponentData<UnitFormationMember>(unitEntity);

                if (!_entityManager.Exists(member.Group) ||
                    !_entityManager.HasComponent<UnitFormationGroup>(member.Group))
                {
                    continue;
                }

                UnitFormationGroup group =
                    _entityManager.GetComponentData<UnitFormationGroup>(member.Group);

                if (group.TacticalMode == _selectedTacticalMode)
                    continue;

                group.TacticalMode = _selectedTacticalMode;
                _entityManager.SetComponentData(member.Group, group);
                updatedGroups++;
            }

            if (updatedGroups > 0)
            {
                UnityEngine.Debug.Log(
                    "Тактический режим изменён. Обновлено групп: " +
                    updatedGroups +
                    ". Режим: " +
                    GetTacticalModeName() +
                    "."
                );
            }
        }

        private string GetTacticalModeName()
        {
            switch (_selectedTacticalMode)
            {
                case UnitFormationTacticalMode.Defend:
                    return "Оборона";

                case UnitFormationTacticalMode.HoldPosition:
                    return "Удержание позиции";

                case UnitFormationTacticalMode.Withdraw:
                    return "Организованный отход";

                default:
                    return "Наступление";
            }
        }

        private string GetFormationTypeName()
        {
            switch (_selectedFormationType)
            {
                case UnitFormationType.Line:
                    return "Линия";

                case UnitFormationType.Column:
                    return "Колонна";

                default:
                    return "Прямоугольник";
            }
        }

        private void HandleSelectionInput()
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                _dragStart = Mouse.current.position.ReadValue();
                _dragCurrent = _dragStart;
                _isDragging = false;
            }

            if (Mouse.current.leftButton.isPressed)
            {
                _dragCurrent = Mouse.current.position.ReadValue();

                float distance = Vector2.Distance(
                    _dragStart,
                    _dragCurrent
                );

                if (distance >= DRAG_THRESHOLD)
                    _isDragging = true;
            }

            if (Mouse.current.leftButton.wasReleasedThisFrame)
            {
                _dragCurrent = Mouse.current.position.ReadValue();

                if (_isDragging)
                    SelectUnitsInRectangle();
                else
                    SelectSingleUnit();

                _isDragging = false;
            }
        }

        private float2 GetMouseWorldPosition()
        {
            Vector2 mousePosition =
                Mouse.current.position.ReadValue();

            float cameraDistance =
                Mathf.Abs(_camera.transform.position.z);

            Vector3 screenPosition = new Vector3(
                mousePosition.x,
                mousePosition.y,
                cameraDistance
            );

            Vector3 worldPosition =
                _camera.ScreenToWorldPoint(screenPosition);

            return new float2(
                worldPosition.x,
                worldPosition.y
            );
        }

        private Rect GetSelectionRectangle()
        {
            float minX = Mathf.Min(_dragStart.x, _dragCurrent.x);
            float maxX = Mathf.Max(_dragStart.x, _dragCurrent.x);

            float minY = Mathf.Min(_dragStart.y, _dragCurrent.y);
            float maxY = Mathf.Max(_dragStart.y, _dragCurrent.y);

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private void SelectSingleUnit()
        {
            float2 mousePosition = GetMouseWorldPosition();

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            Entity nearestEntity = Entity.Null;

            float bestDistanceSq =
                SELECTION_RADIUS * SELECTION_RADIUS;

            ClearSelection(entities);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                float distanceSq = math.distancesq(
                    mousePosition,
                    position.Value
                );

                if (distanceSq < bestDistanceSq)
                {
                    bestDistanceSq = distanceSq;
                    nearestEntity = entity;
                }
            }

            if (nearestEntity != Entity.Null)
                SetSelected(nearestEntity, true);
        }

        private void SelectUnitsInRectangle()
        {
            Rect selectionRect = GetSelectionRectangle();

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            ClearSelection(entities);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                Vector3 worldPosition = new Vector3(
                    position.Value.x,
                    position.Value.y,
                    0f
                );

                Vector3 screenPosition =
                    _camera.WorldToScreenPoint(worldPosition);

                if (screenPosition.z < 0f)
                    continue;

                bool insideRectangle = selectionRect.Contains(
                    new Vector2(
                        screenPosition.x,
                        screenPosition.y
                    )
                );

                if (insideRectangle)
                    SetSelected(entity, true);
            }
        }

        private void ClearSelection(NativeArray<Entity> entities)
        {
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                if (order.IsSelected == 0)
                    continue;

                order.IsSelected = 0;

                _entityManager.SetComponentData(entity, order);
            }
        }

        private void SetSelected(Entity entity, bool selected)
        {
            UnitPlayerOrder order =
                _entityManager.GetComponentData<UnitPlayerOrder>(entity);

            order.IsSelected = selected ? (byte)1 : (byte)0;

            _entityManager.SetComponentData(entity, order);
        }

        private int GetSelectedTeam(
            NativeArray<Entity> entities,
            out bool found)
        {
            found = false;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                if (order.IsSelected == 0)
                    continue;

                found = true;

                return _entityManager
                    .GetComponentData<UnitTeam>(entity).Value;
            }

            return -1;
        }

        private Entity FindEnemyAtMouse(
            float2 mousePosition,
            int selectedTeam)
        {
            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            Entity nearestEnemy = Entity.Null;

            float bestDistanceSq =
                SELECTION_RADIUS * SELECTION_RADIUS;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitTeam team =
                    _entityManager.GetComponentData<UnitTeam>(entity);

                if (team.Value == selectedTeam)
                    continue;

                UnitHealth health =
                    _entityManager.GetComponentData<UnitHealth>(entity);

                if (health.Current <= 0f)
                    continue;

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(entity);

                float distanceSq = math.distancesq(
                    mousePosition,
                    position.Value
                );

                if (distanceSq < bestDistanceSq)
                {
                    bestDistanceSq = distanceSq;
                    nearestEnemy = entity;
                }
            }

            return nearestEnemy;
        }

        private void IssueFocusFireOrder()
        {
            float2 mousePosition = GetMouseWorldPosition();

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            int selectedTeam = GetSelectedTeam(
                entities,
                out bool hasSelection
            );

            if (!hasSelection)
                return;

            Entity target = FindEnemyAtMouse(
                mousePosition,
                selectedTeam
            );

            if (target == Entity.Null)
                return;

            int targetTeam =
                _entityManager.GetComponentData<UnitTeam>(target).Value;

            int assignedCount = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                if (order.IsSelected == 0)
                    continue;

                UnitTeam team =
                    _entityManager.GetComponentData<UnitTeam>(entity);

                if (team.Value == targetTeam)
                    continue;

                DetachFromFormation(entity);

                UnitAttackTargetOrder attackOrder =
                    _entityManager.GetComponentData<UnitAttackTargetOrder>(
                        entity
                    );

                attackOrder.Target = target;
                attackOrder.HasTarget = 1;

                order.OrderType = UnitPlayerOrderType.Attack;
                order.HasMoveOrder = 0;
                AdvanceOrderRevision(ref order);

                _entityManager.SetComponentData(entity, attackOrder);
                _entityManager.SetComponentData(entity, order);

                assignedCount++;
            }

            if (assignedCount > 0)
            {
                UnityEngine.Debug.Log(
                    "Приказ фокусировки огня назначен. Количество юнитов: " +
                    assignedCount
                );
            }
        }

        private void IssueMoveOrder()
        {
            if (Keyboard.current == null)
                return;

            UnitPlayerOrderType orderType =
                GetRequestedOrderType();

            float2 destination = GetMouseWorldPosition();

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            int selectedCount = 0;
            float2 center = float2.zero;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                if (order.IsSelected == 0)
                    continue;

                selectedCount++;

                center += _entityManager
                    .GetComponentData<UnitPosition>(entity).Value;
            }

            if (selectedCount == 0)
                return;

            if (orderType == UnitPlayerOrderType.Hold)
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];

                    UnitPlayerOrder order =
                        _entityManager.GetComponentData<UnitPlayerOrder>(
                            entity
                        );

                    if (order.IsSelected == 0)
                        continue;

                    DetachFromFormation(entity);

                    order.OrderType = UnitPlayerOrderType.Hold;
                    order.HasMoveOrder = 0;
                    AdvanceOrderRevision(ref order);

                    UnitAttackTargetOrder attackOrder =
                        _entityManager.GetComponentData<UnitAttackTargetOrder>(
                            entity
                        );

                    attackOrder.Target = Entity.Null;
                    attackOrder.HasTarget = 0;

                    _entityManager.SetComponentData(entity, order);
                    _entityManager.SetComponentData(entity, attackOrder);
                }

                return;
            }

            // Одиночный юнит получает прямой приказ без создания формации.
            // Это исключает зависимость движения от скорости виртуального центра группы.
            if (selectedCount == 1)
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity entity = entities[i];

                    UnitPlayerOrder order =
                        _entityManager.GetComponentData<UnitPlayerOrder>(entity);

                    if (order.IsSelected == 0)
                        continue;

                    DetachFromFormation(entity);

                    order.Destination = destination;
                    order.OrderType = orderType;
                    order.HasMoveOrder = 1;
                    AdvanceOrderRevision(ref order);

                    UnitAttackTargetOrder attackOrder =
                        _entityManager.GetComponentData<UnitAttackTargetOrder>(
                            entity
                        );

                    attackOrder.Target = Entity.Null;
                    attackOrder.HasTarget = 0;

                    _entityManager.SetComponentData(entity, order);
                    _entityManager.SetComponentData(entity, attackOrder);

                    UnityEngine.Debug.Log(
                        "Одиночному юниту назначен приказ движения."
                    );

                    break;
                }

                return;
            }

            center /= selectedCount;

            float2 forward = math.normalizesafe(
                destination - center,
                new float2(0f, 1f)
            );

            UnitFormationSlotUtility.CalculateDimensions(
                selectedCount,
                _selectedFormationType,
                out int columns,
                out int rows
            );

            // Создаём отдельную ECS-сущность для нового приказа группы.
            Entity groupEntity = _entityManager.CreateEntity(
                typeof(UnitFormationGroup)
            );

            _entityManager.AddBuffer<UnitFormationMemberElement>(groupEntity);

            UnitFormationGroup group = new UnitFormationGroup
            {
                Destination = destination,
                CurrentPosition = center,
                Forward = forward,
                Spacing = FORMATION_SPACING,
                Columns = columns,
                Rows = rows,
                MemberCount = selectedCount,
                FormationType = _selectedFormationType,
                TacticalMode = _selectedTacticalMode,
                IsMoving = 1
            };

            _entityManager.SetComponentData(groupEntity, group);

            int slotIndex = 0;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(
                        entity
                    );

                if (order.IsSelected == 0)
                    continue;

                // Повторный приказ освобождает прежний слот.
                DetachFromFormation(entity);

                UnitFormationMember member = new UnitFormationMember
                {
                    Group = groupEntity,
                    SlotIndex = slotIndex
                };

                _entityManager.AddComponentData(entity, member);
                _entityManager
                    .GetBuffer<UnitFormationMemberElement>(groupEntity)
                    .Add(new UnitFormationMemberElement
                    {
                        Value = entity
                    });

                // На этом этапе индивидуальная точка назначения сохраняется
                // для совместимости с текущей системой приказов.
                order.Destination =
                    UnitFormationSlotUtility.CalculatePosition(
                        group,
                        slotIndex
                    );

                order.OrderType = orderType;
                order.HasMoveOrder = 1;
                AdvanceOrderRevision(ref order);

                UnitAttackTargetOrder attackOrder =
                    _entityManager.GetComponentData<UnitAttackTargetOrder>(
                        entity
                    );

                attackOrder.Target = Entity.Null;
                attackOrder.HasTarget = 0;

                _entityManager.SetComponentData(entity, order);
                _entityManager.SetComponentData(entity, attackOrder);

                slotIndex++;
            }

            UnityEngine.Debug.Log(
                "Создана группа юнитов. Участников: " +
                selectedCount +
                ". Количество колонок: " +
                columns +
                ". Количество рядов: " +
                rows +
                ". Тип построения: " +
                GetFormationTypeName() +
                "."
            );
        }

        private void DetachFromFormation(Entity entity)
        {
            if (!_entityManager.HasComponent<UnitFormationMember>(entity))
                return;

            UnitFormationMember member =
                _entityManager.GetComponentData<UnitFormationMember>(entity);

            if (_entityManager.Exists(member.Group) &&
                _entityManager.HasComponent<UnitFormationGroup>(member.Group))
            {
                UnitFormationGroup group =
                    _entityManager.GetComponentData<UnitFormationGroup>(
                        member.Group
                    );

                if (_entityManager.HasBuffer<UnitFormationMemberElement>(
                    member.Group
                ))
                {
                    DynamicBuffer<UnitFormationMemberElement> members =
                        _entityManager.GetBuffer<UnitFormationMemberElement>(
                            member.Group
                        );

                    for (int i = 0; i < members.Length; i++)
                    {
                        if (members[i].Value != entity)
                            continue;

                        members.RemoveAt(i);
                        break;
                    }

                    group.MemberCount = members.Length;
                }
                else
                {
                    group.MemberCount = math.max(0, group.MemberCount - 1);
                }

                if (group.MemberCount == 0)
                {
                    _entityManager.DestroyEntity(member.Group);
                }
                else
                {
                    _entityManager.SetComponentData(member.Group, group);
                }
            }

            _entityManager.RemoveComponent<UnitFormationMember>(entity);
        }

        private static void AdvanceOrderRevision(ref UnitPlayerOrder order)
        {
            unchecked
            {
                order.OrderRevision++;

                if (order.OrderRevision == 0)
                    order.OrderRevision = 1;
            }
        }

        private UnitPlayerOrderType GetRequestedOrderType()
        {
            if (Keyboard.current.rKey.isPressed)
                return UnitPlayerOrderType.Retreat;

            if (Keyboard.current.hKey.isPressed)
                return UnitPlayerOrderType.Hold;

            if (Keyboard.current.aKey.isPressed)
                return UnitPlayerOrderType.Attack;

            return UnitPlayerOrderType.Move;
        }

        private void OnGUI()
        {
            GUI.Label(
                new Rect(12f, 12f, 1100f, 24f),
                "Формация: " + GetFormationTypeName() +
                " | 1 — прямоугольник, 2 — линия, 3 — колонна" +
                " | Тактика: " + GetTacticalModeName() +
                " | 4 — наступление, 5 — оборона, 6 — удержание, 7 — отход"
            );

            if (!_isDragging)
                return;

            Rect selectionRect = GetSelectionRectangle();

            selectionRect.y =
                Screen.height - selectionRect.yMax;

            Color previousColor = GUI.color;

            GUI.color = new Color(0.2f, 0.8f, 1f, 0.2f);

            GUI.DrawTexture(
                selectionRect,
                Texture2D.whiteTexture
            );

            GUI.color = new Color(0.2f, 0.8f, 1f, 0.9f);

            GUI.DrawTexture(
                new Rect(
                    selectionRect.x,
                    selectionRect.y,
                    selectionRect.width,
                    2f
                ),
                Texture2D.whiteTexture
            );

            GUI.DrawTexture(
                new Rect(
                    selectionRect.x,
                    selectionRect.yMax - 2f,
                    selectionRect.width,
                    2f
                ),
                Texture2D.whiteTexture
            );

            GUI.DrawTexture(
                new Rect(
                    selectionRect.x,
                    selectionRect.y,
                    2f,
                    selectionRect.height
                ),
                Texture2D.whiteTexture
            );

            GUI.DrawTexture(
                new Rect(
                    selectionRect.xMax - 2f,
                    selectionRect.y,
                    2f,
                    selectionRect.height
                ),
                Texture2D.whiteTexture
            );

            GUI.color = previousColor;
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
        }
    }
}
