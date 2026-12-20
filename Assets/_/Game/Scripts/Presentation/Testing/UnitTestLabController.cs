using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Testing;
using ModernWarfareRTS.Simulation.Units;
using ModernWarfareRTS.Presentation.Units;

namespace ModernWarfareRTS.Presentation.Testing
{
    /// <summary>
    /// Локальная панель тестирования ECS-механик без автоматического начала боя.
    /// </summary>
    public sealed class UnitTestLabController : MonoBehaviour
    {
        private const int BLUE_TEAM = 0;
        private const int RED_TEAM = 1;

        private static readonly string[] ROLE_NAMES =
        {
            "Танки",
            "Пехота",
            "БМП",
            "Разведка",
            "Огневая поддержка",
            "Поддержка"
        };

        private static readonly string[] VISUAL_PROFILE_NAMES =
        {
            "Профиль 0", "Профиль 1", "Профиль 2",
            "Профиль 3", "Профиль 4", "Профиль 5"
        };

        private static readonly string[] TEAM_NAMES =
        {
            "Синяя команда",
            "Красная команда"
        };

        private static readonly string[] MOVEMENT_TYPE_NAMES =
        {
            "Гусеничная",
            "Колёсная",
            "Пехота"
        };

        private World _world;
        private EntityManager _entityManager;
        private Entity _modeEntity = Entity.Null;

        private EntityQuery _unitQuery;
        private EntityQuery _projectileQuery;
        private EntityQuery _damageEventQuery;
        private EntityQuery _explosionEventQuery;
        private EntityQuery _formationQuery;
        private EntityQuery _catalogQuery;
        private EntityQuery _weaponProfileCatalogQuery;

        private EntityArchetype _unitArchetype;

        private bool _queriesCreated;
        private bool _ownsModeEntity;
        private static bool _panelActive;
        private string _statusMessage = "Подготовка тестовой лаборатории...";
        private int _selectedRole = (int)UnitRole.InfantryFightingVehicle;
        private int _selectedVisualProfileId = (int)UnitRole.InfantryFightingVehicle;
        private int _selectedMovementType = (int)UnitMovementType.Tracked;
        private int _selectedTeam = BLUE_TEAM;
        private int _spawnCount = 10;
        private float _spawnSpacing = 1.5f;
        private float _simulationSpeed = 1f;
        private int _spawnWaveIndex;
        private int _unitCount;
        private int _projectileCount;
        private int _formationCount;
        private float _nextStatisticsTime;
        private Vector2 _scrollPosition;

        private void Awake()
        {
            _world = World.DefaultGameObjectInjectionWorld;

            if (_world == null || !_world.IsCreated)
            {
                UnityEngine.Debug.LogError(
                    "Тестовая лаборатория: не найден активный ECS World."
                );
                enabled = false;
                return;
            }

            _entityManager = _world.EntityManager;

            using EntityQuery modeQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTestLabModeTag>()
            );

            if (modeQuery.IsEmptyIgnoreFilter)
            {
                _modeEntity = _entityManager.CreateEntity(typeof(UnitTestLabModeTag));
                _ownsModeEntity = true;
            }
            else
            {
                _modeEntity = modeQuery.GetSingletonEntity();
            }

            _panelActive = true;
        }

        private void Start()
        {
            if (_world == null || !_world.IsCreated)
                return;

            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>()
            );

            _projectileQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ProjectileTag>()
            );

            _damageEventQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ProjectileDamageEvent>()
            );

            _explosionEventQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ProjectileExplosionEvent>()
            );

            _formationQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitFormationGroup>()
            );

            _catalogQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<DefaultProjectileDefinitionTag>()
            );
            _weaponProfileCatalogQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitWeaponProfileCatalogTag>()
            );

            UnitVehicleSpritePresentation presentation =
                FindFirstObjectByType<UnitVehicleSpritePresentation>();
            if (presentation != null)
            {
                UnitWeaponProfileCatalogRuntime.Ensure(
                    _entityManager,
                    presentation.ProfilesById
                );

                UnitDefinitionCatalogRuntime.Ensure(
                    _entityManager,
                    presentation.UnitDefinitions
                );
            }

            _unitArchetype = _entityManager.CreateArchetype(
                typeof(UnitTag),
                typeof(UnitPosition),
                typeof(UnitMovement),
                typeof(UnitMovementIntent),
                typeof(UnitMovementConfiguration),
                typeof(UnitMovementState),
                typeof(UnitDetectionRange),
                typeof(UnitTeam),
                typeof(UnitRoleComponent),
                typeof(UnitVisualProfileId),
                typeof(UnitDetectedTarget),
                typeof(UnitCurrentTarget),
                typeof(UnitTurretState),
                typeof(UnitWeaponState),
                typeof(UnitWeaponFirePointState),
                typeof(UnitHealth),
                typeof(UnitWeaponStats),
                typeof(UnitWeaponCooldown),
                typeof(UnitShotSequence),
                typeof(UnitPlayerOrder),
                typeof(UnitAttackTargetOrder)
            );

            _queriesCreated = true;

            // Если стартовая ECS-система успела создать армию до инициализации панели,
            // удаляем её: тестовая сцена всегда должна начинаться пустой.
            ClearSimulation();

            _statusMessage = "Готово. Выберите состав и создайте тестовый сценарий.";

            UnityEngine.Debug.Log(
                "Тестовая лаборатория запущена. Автоматическое создание стартовой армии отключено."
            );
        }

        private void Update()
        {
            if (!_queriesCreated)
                return;

            if (Time.unscaledTime < _nextStatisticsTime)
                return;

            _nextStatisticsTime = Time.unscaledTime + 0.5f;

            _unitCount = _unitQuery.CalculateEntityCount();
            _projectileCount = _projectileQuery.CalculateEntityCount();
            _formationCount = _formationQuery.CalculateEntityCount();
        }

        public static bool IsPointerOverPanel(Vector2 mousePosition)
        {
            if (!_panelActive)
                return false;

            Vector2 guiPosition = new Vector2(
                mousePosition.x,
                Screen.height - mousePosition.y
            );

            Rect panelRect = new Rect(
                12f,
                12f,
                350f,
                Mathf.Min(Screen.height - 24f, 760f)
            );

            return panelRect.Contains(guiPosition);
        }

        private void OnGUI()
        {
            if (!_queriesCreated)
                return;

            GUILayout.BeginArea(
                new Rect(12f, 12f, 350f, Mathf.Min(Screen.height - 24f, 760f)),
                GUI.skin.box
            );

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);

            GUILayout.Label("ТЕСТОВАЯ ЛАБОРАТОРИЯ", GUI.skin.label);
            GUILayout.Label(_statusMessage, GUI.skin.box);

            GUILayout.Space(8f);
            GUILayout.Label("Тип юнита");
            _selectedRole = GUILayout.SelectionGrid(
                _selectedRole,
                ROLE_NAMES,
                2
            );

            GUILayout.Space(6f);
            GUILayout.Label("Визуальная модель (профиль)");
            _selectedVisualProfileId = GUILayout.SelectionGrid(
                _selectedVisualProfileId,
                VISUAL_PROFILE_NAMES,
                3
            );

            GUILayout.Space(6f);
            GUILayout.Label("Модель передвижения");
            _selectedMovementType = GUILayout.SelectionGrid(
                _selectedMovementType,
                MOVEMENT_TYPE_NAMES,
                3
            );

            GUILayout.Space(6f);
            GUILayout.Label("Команда");
            _selectedTeam = GUILayout.SelectionGrid(
                _selectedTeam,
                TEAM_NAMES,
                2
            );

            GUILayout.Space(6f);
            GUILayout.Label("Количество: " + _spawnCount);
            _spawnCount = Mathf.RoundToInt(
                GUILayout.HorizontalSlider(_spawnCount, 1f, 100f)
            );

            GUILayout.Label("Интервал построения: " + _spawnSpacing.ToString("0.00"));
            _spawnSpacing = GUILayout.HorizontalSlider(
                _spawnSpacing,
                0.75f,
                3f
            );

            GUILayout.Space(8f);

            if (GUILayout.Button("Создать выбранных юнитов"))
                SpawnSelectedUnits();

            if (GUILayout.Button("Создать столкновение двух команд"))
                SpawnEngagementScenario();

            if (GUILayout.Button("Очистить тестовую сцену"))
                ClearSimulation();

            GUILayout.Space(10f);
            GUILayout.Label("Управление симуляцией");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Пауза"))
                SetSimulationSpeed(0f);
            if (GUILayout.Button("0.25x"))
                SetSimulationSpeed(0.25f);
            if (GUILayout.Button("1x"))
                SetSimulationSpeed(1f);
            if (GUILayout.Button("2x"))
                SetSimulationSpeed(2f);
            GUILayout.EndHorizontal();

            GUILayout.Label(
                "Текущая скорость: " + _simulationSpeed.ToString("0.##") + "x"
            );

            GUILayout.Space(10f);
            GUILayout.Label("Состояние симуляции");
            GUILayout.Label("Юниты: " + _unitCount);
            GUILayout.Label("Снаряды: " + _projectileCount);
            GUILayout.Label("Группы формаций: " + _formationCount);

            GUILayout.Space(10f);
            GUILayout.Label("Игровое управление");
            GUILayout.Label("ЛКМ — выделение юнита или рамкой.");
            GUILayout.Label("ПКМ — приказ движения.");
            GUILayout.Label("F + ПКМ — фокус огня по цели.");
            GUILayout.Label("1 / 2 / 3 — прямоугольник / линия / колонна.");
            GUILayout.Label("4 / 5 / 6 / 7 — наступление / оборона / удержание / отход.");

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void SpawnSelectedUnits()
        {
            float x = _selectedTeam == BLUE_TEAM ? -7f : 7f;

            // Первую группу размещаем в центре экрана, следующие — вокруг неё.
            int spawnSlot = _spawnWaveIndex % 5;
            float y = spawnSlot == 0 ? 0f :
                spawnSlot == 1 ? 3f :
                spawnSlot == 2 ? -3f :
                spawnSlot == 3 ? 6f : -6f;

            _spawnWaveIndex++;

            int created = SpawnUnits(
                (UnitRole)_selectedRole,
                _selectedTeam,
                _spawnCount,
                new float2(x, y),
                (UnitMovementType)_selectedMovementType,
                _selectedVisualProfileId
            );

            _statusMessage = "Создано юнитов: " + created + ".";
        }

        private void SpawnEngagementScenario()
        {
            int blueCreated = SpawnUnits(
                (UnitRole)_selectedRole,
                BLUE_TEAM,
                _spawnCount,
                new float2(-4f, 0f),
                (UnitMovementType)_selectedMovementType,
                _selectedVisualProfileId
            );

            int redCreated = SpawnUnits(
                (UnitRole)_selectedRole,
                RED_TEAM,
                _spawnCount,
                new float2(4f, 0f),
                (UnitMovementType)_selectedMovementType,
                _selectedVisualProfileId
            );

            _statusMessage =
                "Сценарий создан. Синяя команда: " + blueCreated +
                ", красная команда: " + redCreated + ".";

            UnityEngine.Debug.Log(_statusMessage);
        }

        private int SpawnUnits(
            UnitRole role,
            int team,
            int count,
            float2 center,
            UnitMovementType movementType,
            int visualProfileId)
        {
            if (_catalogQuery.IsEmptyIgnoreFilter)
            {
                _statusMessage =
                    "Не найден каталог боеприпасов. Проверьте объект ProjectileDefinitionsScene.";
                UnityEngine.Debug.LogError(_statusMessage);
                return 0;
            }

            Entity catalogEntity = _catalogQuery.GetSingletonEntity();

            DynamicBuffer<ProjectileDefinitionData> definitions =
                _entityManager.GetBuffer<ProjectileDefinitionData>(
                    catalogEntity,
                    true
                );

            int projectileType = GetProjectileTypeForRole(role);

            if (!TryGetDefinition(
                definitions,
                projectileType,
                out ProjectileDefinitionData definition))
            {
                if (!TryGetDefinition(
                    definitions,
                    (int)ProjectileType.Bullet,
                    out definition))
                {
                    _statusMessage =
                        "В каталоге отсутствует стандартная конфигурация пули.";
                    UnityEngine.Debug.LogError(_statusMessage);
                    return 0;
                }
            }

            if (_weaponProfileCatalogQuery.IsEmptyIgnoreFilter)
            {
                _statusMessage =
                    "Не найден ECS-каталог вооружения. Проверьте UnitVehicleSpritePresentation и назначенные профили.";
                UnityEngine.Debug.LogError(_statusMessage);
                return 0;
            }

            Entity weaponCatalogEntity = _weaponProfileCatalogQuery.GetSingletonEntity();
            DynamicBuffer<UnitWeaponProfileData> weaponProfiles =
                _entityManager.GetBuffer<UnitWeaponProfileData>(weaponCatalogEntity, true);
            DynamicBuffer<UnitWeaponProfileFirePointData> profileFirePoints =
                _entityManager.GetBuffer<UnitWeaponProfileFirePointData>(weaponCatalogEntity, true);

            GetRoleStats(
                role,
                out float speed,
                out float detectionRange,
                out float health,
                out float weaponRange,
                out float damageMultiplier,
                out float reloadTime
            );

            using NativeArray<Entity> entities = _entityManager.CreateEntity(
                _unitArchetype,
                count,
                Allocator.Temp
            );

            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));

            for (int i = 0; i < entities.Length; i++)
            {
                int column = i % columns;
                int row = i / columns;

                float2 position = center + new float2(
                    (column - (columns - 1) * 0.5f) * _spawnSpacing,
                    (row - (Mathf.CeilToInt((float)count / columns) - 1) * 0.5f) *
                    _spawnSpacing
                );

                Entity entity = entities[i];

                _entityManager.SetComponentData(entity,
                    new UnitPosition { Value = position });

                _entityManager.SetComponentData(entity,
                    new UnitMovement
                    {
                        Direction = float2.zero,
                        Speed = 0f
                    });

                _entityManager.SetComponentData(entity,
                    UnitMovementConfigurationFactory.Create(movementType, speed));

                float2 initialHeading = UnitMovementConfigurationFactory.GetInitialHeading();
                _entityManager.SetComponentData(entity,
                    new UnitMovementState
                    {
                        Heading = initialHeading,
                        CurrentSpeed = 0f,
                        AngularVelocity = 0f
                    });

                float initialTurretAngle = math.atan2(initialHeading.y, initialHeading.x);
                _entityManager.SetComponentData(entity,
                    new UnitTurretState
                    {
                        CurrentAngleRadians = initialTurretAngle,
                        DesiredAngleRadians = initialTurretAngle,
                        TurnSpeedRadiansPerSecond = math.PI,
                        HasTarget = 0
                    });

                CopyWeaponProfileToUnit(
                    _entityManager,
                    entity,
                    visualProfileId,
                    initialTurretAngle,
                    weaponProfiles,
                    profileFirePoints
                );

                _entityManager.SetComponentData(entity,
                    new UnitMovementIntent
                    {
                        Direction = float2.zero,
                        Priority = UnitMovementIntent.PriorityNone
                    });

                _entityManager.SetComponentData(entity,
                    new UnitDetectionRange { Radius = detectionRange });

                _entityManager.SetComponentData(entity,
                    new UnitTeam { Value = team });

                _entityManager.SetComponentData(entity,
                    new UnitRoleComponent { Value = role });

                _entityManager.SetComponentData(entity,
                    new UnitVisualProfileId { Value = visualProfileId });

                _entityManager.SetComponentData(entity,
                    new UnitCurrentTarget { Value = Entity.Null });

                _entityManager.SetComponentData(entity,
                    new UnitHealth
                    {
                        Current = health,
                        Max = health
                    });

                _entityManager.SetComponentData(entity,
                    new UnitWeaponStats
                    {
                        Damage = definition.Damage * damageMultiplier,
                        Range = weaponRange,
                        ReloadTime = reloadTime,
                        ProjectileSpeed = definition.Speed,
                        ProjectileType = definition.Type,
                        MaxLifetime = definition.MaxLifetime,
                        MaxTravelDistance = definition.MaxTravelDistance,
                        SpreadAngleDegrees = definition.SpreadAngleDegrees,
                        ExplosionRadius = definition.ExplosionRadius,
                        FuseDelay = definition.FuseDelay,
                        GravityScale = definition.GravityScale
                    });

                _entityManager.SetComponentData(entity,
                    new UnitWeaponCooldown { Remaining = 0f });

                _entityManager.SetComponentData(entity,
                    new UnitShotSequence { Value = 0 });

                _entityManager.SetComponentData(entity,
                    new UnitPlayerOrder
                    {
                        Destination = position,
                        OrderType = UnitPlayerOrderType.Move,
                        HasMoveOrder = 0,
                        IsSelected = 0
                    });

                _entityManager.SetComponentData(entity,
                    new UnitAttackTargetOrder
                    {
                        Target = Entity.Null,
                        HasTarget = 0
                    });

                _entityManager.GetBuffer<UnitDetectedTarget>(entity).Clear();
            }

            return entities.Length;
        }

        private static void CopyWeaponProfileToUnit(
            EntityManager entityManager,
            Entity unit,
            int profileId,
            float initialParentAngle,
            DynamicBuffer<UnitWeaponProfileData> profiles,
            DynamicBuffer<UnitWeaponProfileFirePointData> firePoints)
        {
            DynamicBuffer<UnitWeaponState> weaponStates =
                entityManager.GetBuffer<UnitWeaponState>(unit);
            DynamicBuffer<UnitWeaponFirePointState> unitFirePoints =
                entityManager.GetBuffer<UnitWeaponFirePointState>(unit);

            for (int i = 0; i < profiles.Length; i++)
            {
                UnitWeaponProfileData profile = profiles[i];
                if (profile.ProfileId != profileId)
                    continue;

                float initialWeaponAngle =
                    initialParentAngle + profile.RotationOffsetRadians;

                weaponStates.Add(new UnitWeaponState
                {
                    SlotId = profile.SlotId,
                    ParentPart = profile.ParentPart,
                    MountOffset = profile.MountOffset,
                    RotationOffsetRadians = profile.RotationOffsetRadians,
                    HasSeparateMount = profile.HasSeparateMount,
                    AimIndependently = profile.AimIndependently,
                    TurnSpeedRadiansPerSecond = profile.TurnSpeedRadiansPerSecond,
                    CurrentAngleRadians = initialWeaponAngle,
                    DesiredAngleRadians = initialWeaponAngle,
                    Target = Entity.Null,
                    CooldownRemaining = 0f,
                    ShotSequence = 0,
                    Damage = profile.Damage,
                    Range = profile.Range,
                    ReloadTime = profile.ReloadTime,
                    ProjectileSpeed = profile.ProjectileSpeed,
                    ProjectileType = profile.ProjectileType,
                    MaxLifetime = profile.MaxLifetime,
                    MaxTravelDistance = profile.MaxTravelDistance,
                    SpreadAngleRadians = profile.SpreadAngleRadians,
                    ExplosionRadius = profile.ExplosionRadius,
                    FuseDelay = profile.FuseDelay,
                    GravityScale = profile.GravityScale,
                    UseBurstFire = profile.UseBurstFire,
                    BurstSizeMin = profile.BurstSizeMin,
                    BurstSizeMax = profile.BurstSizeMax,
                    BurstShotInterval = profile.BurstShotInterval,
                    BurstPauseMin = profile.BurstPauseMin,
                    BurstPauseMax = profile.BurstPauseMax,
                    ShortBurstPauseMaxFactor = profile.ShortBurstPauseMaxFactor,
                    BurstShotsRemaining = 0,
                    BurstShotsTotal = 0
                });

                for (int pointIndex = 0; pointIndex < firePoints.Length; pointIndex++)
                {
                    UnitWeaponProfileFirePointData firePoint = firePoints[pointIndex];
                    if (firePoint.ProfileId != profileId || firePoint.SlotId != profile.SlotId)
                        continue;

                    unitFirePoints.Add(new UnitWeaponFirePointState
                    {
                        SlotId = firePoint.SlotId,
                        PointId = firePoint.PointId,
                        LocalPosition = firePoint.LocalPosition
                    });
                }
            }
        }

        private void ClearSimulation()
        {
            if (!_queriesCreated)
                return;

            DestroyQueryEntities(_damageEventQuery);
            DestroyQueryEntities(_explosionEventQuery);
            DestroyQueryEntities(_projectileQuery);
            DestroyQueryEntities(_unitQuery);
            DestroyQueryEntities(_formationQuery);

            _spawnWaveIndex = 0;
            _unitCount = 0;
            _projectileCount = 0;
            _formationCount = 0;
            _statusMessage = "Тестовая сцена очищена.";
        }

        private void DestroyQueryEntities(EntityQuery query)
        {
            using NativeArray<Entity> entities =
                query.ToEntityArray(Allocator.Temp);

            if (entities.Length > 0)
                _entityManager.DestroyEntity(entities);
        }

        private void SetSimulationSpeed(float speed)
        {
            _simulationSpeed = speed;
            Time.timeScale = speed;
        }

        private static int GetProjectileTypeForRole(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Armor:
                case UnitRole.InfantryFightingVehicle:
                    return (int)ProjectileType.TankShell;

                case UnitRole.FireSupport:
                    return (int)ProjectileType.ArtilleryShell;

                case UnitRole.Infantry:
                case UnitRole.Recon:
                case UnitRole.Support:
                default:
                    return (int)ProjectileType.Bullet;
            }
        }

        private static bool TryGetDefinition(
            DynamicBuffer<ProjectileDefinitionData> definitions,
            int type,
            out ProjectileDefinitionData definition)
        {
            for (int i = 0; i < definitions.Length; i++)
            {
                if (definitions[i].Type != type)
                    continue;

                definition = definitions[i];
                return true;
            }

            definition = default;
            return false;
        }

        private static void GetRoleStats(
            UnitRole role,
            out float speed,
            out float detectionRange,
            out float health,
            out float weaponRange,
            out float damageMultiplier,
            out float reloadTime)
        {
            switch (role)
            {
                case UnitRole.Armor:
                    speed = 1.5f;
                    detectionRange = 6f;
                    health = 240f;
                    weaponRange = 6f;
                    damageMultiplier = 2f;
                    reloadTime = 1.8f;
                    break;

                case UnitRole.Infantry:
                    speed = 2f;
                    detectionRange = 5f;
                    health = 100f;
                    weaponRange = 4f;
                    damageMultiplier = 1f;
                    reloadTime = 1f;
                    break;

                case UnitRole.InfantryFightingVehicle:
                    speed = 2.1f;
                    detectionRange = 6f;
                    health = 160f;
                    weaponRange = 4.5f;
                    damageMultiplier = 1.4f;
                    reloadTime = 1.1f;
                    break;

                case UnitRole.Recon:
                    speed = 3.2f;
                    detectionRange = 8f;
                    health = 70f;
                    weaponRange = 3f;
                    damageMultiplier = 0.7f;
                    reloadTime = 0.8f;
                    break;

                case UnitRole.FireSupport:
                    speed = 1.25f;
                    detectionRange = 7f;
                    health = 90f;
                    weaponRange = 8f;
                    damageMultiplier = 2.5f;
                    reloadTime = 2.5f;
                    break;

                case UnitRole.Support:
                default:
                    speed = 1.7f;
                    detectionRange = 5f;
                    health = 120f;
                    weaponRange = 3.5f;
                    damageMultiplier = 0.8f;
                    reloadTime = 1.4f;
                    break;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;

            _panelActive = false;

            if (_ownsModeEntity && _world != null && _world.IsCreated && _modeEntity != Entity.Null &&
                _entityManager.Exists(_modeEntity))
            {
                _entityManager.DestroyEntity(_modeEntity);
            }

            if (_queriesCreated && _world != null && _world.IsCreated)
            {
                _unitQuery.Dispose();
                _projectileQuery.Dispose();
                _damageEventQuery.Dispose();
                _explosionEventQuery.Dispose();
                _formationQuery.Dispose();
                _catalogQuery.Dispose();
                _weaponProfileCatalogQuery.Dispose();
                _queriesCreated = false;
            }
        }
    }
}
