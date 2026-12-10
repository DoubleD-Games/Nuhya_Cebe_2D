
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.UI
{
    public sealed class UnitSelectionPresentation : MonoBehaviour
    {
        private const float REFRESH_INTERVAL = 0.1f;
        private const float SELECTION_CIRCLE_RADIUS = 0.9f;
        private const int CIRCLE_SEGMENTS = 48;

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private World _world;

        private bool _queryCreated;
        private float _nextRefreshTime;

        private readonly List<Vector3> _selectedPositions =
            new List<Vector3>();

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
                ComponentType.ReadOnly<UnitWeaponStats>()
            );

            _queryCreated = true;
        }

        private void LateUpdate()
        {
            if (!_queryCreated)
                return;

            if (Time.unscaledTime < _nextRefreshTime)
                return;

            _nextRefreshTime =
                Time.unscaledTime + REFRESH_INTERVAL;

            RefreshSelectionData();
        }

        private void RefreshSelectionData()
        {
            _selectedPositions.Clear();

            _selectedCount = 0;
            _blueCount = 0;
            _redCount = 0;

            _totalHealth = 0f;
            _totalMaxHealth = 0f;

            _hasSingleUnit = false;

            using NativeArray<Entity> entities =
                _unitQuery.ToEntityArray(Allocator.Temp);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                UnitPlayerOrder order =
                    _entityManager.GetComponentData<UnitPlayerOrder>(
                        entity
                    );

                if (order.IsSelected == 0)
                    continue;

                UnitPosition position =
                    _entityManager.GetComponentData<UnitPosition>(
                        entity
                    );

                UnitHealth health =
                    _entityManager.GetComponentData<UnitHealth>(
                        entity
                    );

                UnitTeam team =
                    _entityManager.GetComponentData<UnitTeam>(
                        entity
                    );

                UnitWeaponStats weapon =
                    _entityManager.GetComponentData<UnitWeaponStats>(
                        entity
                    );

                _selectedPositions.Add(
                    new Vector3(
                        position.Value.x,
                        position.Value.y,
                        0f
                    )
                );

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

                    _singleHealth = health.Current;
                    _singleMaxHealth = health.Max;

                    _singleDamage = weapon.Damage;
                    _singleRange = weapon.Range;
                    _singleReload = weapon.ReloadTime;

                    _singleTeam = team.Value;
                }
            }
        }

        private void OnGUI()
        {
            if (!_queryCreated)
                return;

            GUILayout.BeginArea(
                new Rect(15f, 15f, 300f, 230f),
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

                GUILayout.Label(
                    "Синие: " + _blueCount
                );

                GUILayout.Label(
                    "Красные: " + _redCount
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

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying)
                return;

            if (_selectedPositions.Count == 0)
                return;

            Gizmos.color = new Color(
                0.1f,
                0.65f,
                1f,
                0.9f
            );

            for (int i = 0; i < _selectedPositions.Count; i++)
            {
                DrawSelectionCircle(
                    _selectedPositions[i],
                    SELECTION_CIRCLE_RADIUS
                );
            }
        }

        private void DrawSelectionCircle(
            Vector3 center,
            float radius)
        {
            float angleStep =
                Mathf.PI * 2f / CIRCLE_SEGMENTS;

            Vector3 previousPoint = center +
                new Vector3(radius, 0f, 0f);

            for (int i = 1; i <= CIRCLE_SEGMENTS; i++)
            {
                float angle = angleStep * i;

                Vector3 nextPoint = center +
                    new Vector3(
                        Mathf.Cos(angle) * radius,
                        Mathf.Sin(angle) * radius,
                        0f
                    );

                Gizmos.DrawLine(
                    previousPoint,
                    nextPoint
                );

                previousPoint = nextPoint;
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
        }
    }
}
