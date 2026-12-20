using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using ModernWarfareRTS.Simulation.Projectiles;
using ModernWarfareRTS.Simulation.Units;

namespace ModernWarfareRTS.Presentation.Units
{
    public sealed class UnitVehicleSpritePresentation : MonoBehaviour
    {
        private const int MAX_BATCH_SIZE = 1023;
        private const int MAX_INSTANCES_PER_FRAME = 4096;
        private const float DRAW_Z = -0.02f;

        [Header("Профили визуальных моделей")]
        [Tooltip("Индекс массива соответствует UnitVisualProfileId.Value.")]
        [FormerlySerializedAs("profilesByRole")]
        [SerializeField] private UnitVehicleVisualProfile[] profilesById = new UnitVehicleVisualProfile[6];

        public UnitVehicleVisualProfile[] ProfilesById => profilesById;

        [Header("Игровые профили юнитов")]
        [Tooltip("Массив игровых профилей. Он не обязан совпадать по индексам с массивом визуальных профилей.")]
        [SerializeField] private UnitDefinition[] unitDefinitions = System.Array.Empty<UnitDefinition>();

        public UnitDefinition[] UnitDefinitions => unitDefinitions;

        [Header("Отображение")]
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField] private bool showDebugMessages = true;

        private readonly Dictionary<Sprite, List<Matrix4x4>> _bodyInstancesBySprite = new();
        private readonly Dictionary<Sprite, List<Matrix4x4>> _turretInstancesBySprite = new();
        private readonly Dictionary<Sprite, List<Matrix4x4>> _weaponInstancesBySprite = new();
        private readonly Dictionary<Sprite, Mesh> _meshesBySprite = new();
        private readonly Dictionary<Texture2D, Material> _materialsByTexture = new();
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[MAX_BATCH_SIZE];

        private EntityManager _entityManager;
        private EntityQuery _unitQuery;
        private World _world;
        private bool _queryCreated;
        private string[] _profileSnapshots;
        private string[] _definitionSnapshots;
        private bool _capacityWarningShown;
        private float _nextDiagnosticTime;
        private int _diagnosticEntityCount, _diagnosticProfileCount, _diagnosticBodyCount, _diagnosticTurretCount;
        private int _diagnosticDrawCalls, _diagnosticMeshFailures, _diagnosticMaterialFailures;
        private int _diagnosticWeaponDefinitions, _diagnosticWeaponSpritesAssigned;
        private int _diagnosticWeaponStateBuffers, _diagnosticWeaponStates;
        private int _diagnosticWeaponStateMatches, _diagnosticWeaponStateMisses;
        private int _diagnosticWeaponsWithoutSprite, _diagnosticNullWeaponDefinitions;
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
            UnitWeaponProfileCatalogRuntime.Ensure(_entityManager, unitDefinitions);
            UnitDefinitionCatalogRuntime.Ensure(_entityManager, unitDefinitions);
            _profileSnapshots = CaptureProfileSnapshots();
            _definitionSnapshots = CaptureDefinitionSnapshots();
            _unitQuery = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<UnitTag>(),
                ComponentType.ReadOnly<UnitPosition>(),
                ComponentType.ReadOnly<UnitMovementState>(),
                ComponentType.ReadOnly<UnitVisualProfileId>());
            _queryCreated = true;

            if (showDebugMessages)
                UnityEngine.Debug.Log("Система визуализации корпусов и башен техники запущена.");
        }

        private void LateUpdate()
        {
            if (!_queryCreated) return;
            RefreshChangedProfiles();
            RefreshChangedUnitDefinitions();
            CollectInstances();
            _diagnosticDrawCalls = _diagnosticMeshFailures = _diagnosticMaterialFailures = 0;
            _diagnosticRenderInfo = "отрисовка ещё не проверена";
            DrawInstances();

            if (showDebugMessages && Time.unscaledTime >= _nextDiagnosticTime)
            {
                _nextDiagnosticTime = Time.unscaledTime + 2f;
                LogDiagnostics();
            }
        }

        private string[] CaptureDefinitionSnapshots()
        {
            if (unitDefinitions == null)
                return System.Array.Empty<string>();

            string[] snapshots = new string[unitDefinitions.Length];
            for (int i = 0; i < unitDefinitions.Length; i++)
            {
                UnitDefinition definition = unitDefinitions[i];
                if (definition == null)
                {
                    snapshots[i] = null;
                    continue;
                }

                System.Text.StringBuilder snapshot = new System.Text.StringBuilder(
                    JsonUtility.ToJson(definition));

                WeaponDefinition fallbackWeapon = definition.DefaultWeapon;
                snapshot.Append('|');
                snapshot.Append(fallbackWeapon == null ? "null" : JsonUtility.ToJson(fallbackWeapon));
                snapshot.Append('|');
                snapshot.Append(fallbackWeapon == null || fallbackWeapon.ProjectileDefinition == null
                    ? "null"
                    : JsonUtility.ToJson(fallbackWeapon.ProjectileDefinition));

                UnitWeaponAssignment[] assignments = definition.WeaponAssignments;
                if (assignments != null)
                {
                    for (int assignmentIndex = 0; assignmentIndex < assignments.Length; assignmentIndex++)
                    {
                        UnitWeaponAssignment assignment = assignments[assignmentIndex];
                        snapshot.Append('|');
                        snapshot.Append(assignment == null ? "null" : assignment.SlotId);
                        snapshot.Append('|');
                        snapshot.Append(assignment == null || assignment.Weapon == null
                            ? "null"
                            : JsonUtility.ToJson(assignment.Weapon));
                        snapshot.Append('|');
                        snapshot.Append(assignment == null || assignment.Weapon == null ||
                                        assignment.Weapon.ProjectileDefinition == null
                            ? "null"
                            : JsonUtility.ToJson(assignment.Weapon.ProjectileDefinition));
                    }
                }

                snapshots[i] = snapshot.ToString();
            }

            return snapshots;
        }

        private void RefreshChangedUnitDefinitions()
        {
            string[] currentSnapshots = CaptureDefinitionSnapshots();
            int previousLength = _definitionSnapshots == null ? 0 : _definitionSnapshots.Length;
            bool hasChanges = currentSnapshots.Length != previousLength;

            for (int i = 0; i < currentSnapshots.Length; i++)
            {
                string previous = i < previousLength ? _definitionSnapshots[i] : null;
                if (!string.Equals(previous, currentSnapshots[i], System.StringComparison.Ordinal))
                {
                    hasChanges = true;
                    break;
                }
            }

            if (!hasChanges)
                return;

            UnitDefinitionCatalogRuntime.Refresh(_entityManager, unitDefinitions);
            UnitWeaponProfileCatalogRuntime.Refresh(_entityManager, unitDefinitions);
            RefreshAllUnitWeaponConfigurations();
            _definitionSnapshots = currentSnapshots;

            if (showDebugMessages)
                UnityEngine.Debug.Log("Игровые профили и назначения вооружения обновлены для существующих юнитов.");
        }

        private string[] CaptureProfileSnapshots()
        {
            if (profilesById == null)
                return System.Array.Empty<string>();

            string[] snapshots = new string[profilesById.Length];
            for (int i = 0; i < profilesById.Length; i++)
            {
                UnitVehicleVisualProfile profile = profilesById[i];
                snapshots[i] = profile == null ? null : JsonUtility.ToJson(profile);
            }

            return snapshots;
        }

        private void RefreshChangedProfiles()
        {
            string[] currentSnapshots = CaptureProfileSnapshots();
            int previousLength = _profileSnapshots == null ? 0 : _profileSnapshots.Length;
            bool[] changed = new bool[currentSnapshots.Length];
            bool hasChanges = currentSnapshots.Length != previousLength;

            for (int i = 0; i < currentSnapshots.Length; i++)
            {
                string previous = i < previousLength ? _profileSnapshots[i] : null;
                changed[i] = !string.Equals(previous, currentSnapshots[i], System.StringComparison.Ordinal);
                hasChanges |= changed[i];
            }

            if (!hasChanges)
                return;

            UnitWeaponProfileCatalogRuntime.Refresh(_entityManager, unitDefinitions);

            using NativeArray<Entity> entities = _unitQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                int visualProfileId = _entityManager.GetComponentData<UnitVisualProfileId>(entity).Value;

                if (visualProfileId < 0 || visualProfileId >= changed.Length || !changed[visualProfileId])
                    continue;

                int definitionId = _entityManager.HasComponent<UnitDefinitionId>(entity)
                    ? _entityManager.GetComponentData<UnitDefinitionId>(entity).Value
                    : -1;
                UnitDefinition definition = FindUnitDefinition(definitionId);
                if (definition == null)
                    continue;

                UnitVehicleVisualProfile profile = profilesById[visualProfileId];
                if (profile == null ||
                    !_entityManager.HasBuffer<UnitWeaponState>(entity) ||
                    !_entityManager.HasBuffer<UnitWeaponFirePointState>(entity))
                    continue;

                GetUnitPartAngles(entity, out float bodyAngle, out float turretAngle);
                SyncUnitWeaponConfiguration(entity, profile, definition, bodyAngle, turretAngle);
            }

            _profileSnapshots = currentSnapshots;

            if (showDebugMessages)
                UnityEngine.Debug.Log("Изменения геометрии визуальных установок применены к существующим юнитам.");
        }

        private void RefreshAllUnitWeaponConfigurations()
        {
            using NativeArray<Entity> entities = _unitQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                if (!_entityManager.HasComponent<UnitDefinitionId>(entity) ||
                    !_entityManager.HasBuffer<UnitWeaponState>(entity) ||
                    !_entityManager.HasBuffer<UnitWeaponFirePointState>(entity))
                    continue;

                int definitionId = _entityManager.GetComponentData<UnitDefinitionId>(entity).Value;
                UnitDefinition definition = FindUnitDefinition(definitionId);
                if (definition == null)
                    continue;

                int visualProfileId = _entityManager.GetComponentData<UnitVisualProfileId>(entity).Value;
                UnitVehicleVisualProfile profile = definition.VisualProfile;
                if (profile == null && profilesById != null &&
                    visualProfileId >= 0 && visualProfileId < profilesById.Length)
                {
                    profile = profilesById[visualProfileId];
                }

                if (profile == null)
                    continue;

                GetUnitPartAngles(entity, out float bodyAngle, out float turretAngle);
                SyncUnitWeaponConfiguration(entity, profile, definition, bodyAngle, turretAngle);
            }
        }

        private UnitDefinition FindUnitDefinition(int definitionId)
        {
            if (unitDefinitions == null || definitionId < 0)
                return null;

            for (int i = 0; i < unitDefinitions.Length; i++)
            {
                UnitDefinition definition = unitDefinitions[i];
                if (definition != null && definition.DefinitionId == definitionId)
                    return definition;
            }

            return null;
        }

        private void GetUnitPartAngles(Entity entity, out float bodyAngle, out float turretAngle)
        {
            bodyAngle = 0f;
            if (_entityManager.HasComponent<UnitMovementState>(entity))
            {
                float2 heading = _entityManager.GetComponentData<UnitMovementState>(entity).Heading;
                if (math.lengthsq(heading) > 0.0001f)
                    bodyAngle = math.atan2(heading.y, heading.x);
            }

            turretAngle = bodyAngle;
            if (_entityManager.HasComponent<UnitTurretState>(entity))
                turretAngle = _entityManager.GetComponentData<UnitTurretState>(entity).CurrentAngleRadians;
        }

        private void SyncUnitWeaponConfiguration(
            Entity entity,
            UnitVehicleVisualProfile profile,
            UnitDefinition unitDefinition,
            float bodyAngle,
            float turretAngle)
        {
            DynamicBuffer<UnitWeaponState> states =
                _entityManager.GetBuffer<UnitWeaponState>(entity);
            DynamicBuffer<UnitWeaponFirePointState> firePoints =
                _entityManager.GetBuffer<UnitWeaponFirePointState>(entity);

            UnitWeaponVisualDefinition[] mounts = profile.WeaponVisuals;
            var validSlotIds = new HashSet<int>();

            if (mounts != null)
            {
                for (int i = 0; i < mounts.Length; i++)
                {
                    UnitWeaponVisualDefinition mount = mounts[i];
                    if (mount == null || string.IsNullOrWhiteSpace(mount.SlotId))
                        continue;

                    WeaponDefinition weapon =
                        UnitWeaponProfileCatalogBuilder.FindAssignedWeapon(unitDefinition, mount.SlotId);
                    if (weapon == null || weapon.ProjectileDefinition == null)
                        continue;

                    ProjectileDefinition projectile = weapon.ProjectileDefinition;
                    int slotId = GetStableSlotId(mount.SlotId);
                    if (!validSlotIds.Add(slotId))
                        continue;

                    bool attachToTurret = mount.AttachToTurret;
                    UnitWeaponParentPart parentPart = attachToTurret
                        ? UnitWeaponParentPart.Turret
                        : UnitWeaponParentPart.Body;
                    float parentAngle = attachToTurret ? turretAngle : bodyAngle;
                    float rotationOffsetRadians = math.radians(mount.RotationOffset);
                    byte hasSeparateMount = (byte)(mount.HasSeparateSprite ? 1 : 0);
                    byte aimIndependently = (byte)(
                        mount.HasSeparateSprite && mount.AimIndependently ? 1 : 0);

                    int stateIndex = FindWeaponState(states, slotId);
                    UnitWeaponState state = stateIndex >= 0
                        ? states[stateIndex]
                        : new UnitWeaponState
                        {
                            SlotId = slotId,
                            CurrentAngleRadians = parentAngle + rotationOffsetRadians,
                            DesiredAngleRadians = parentAngle + rotationOffsetRadians,
                            Target = Entity.Null
                        };

                    if (stateIndex >= 0 && state.AimIndependently == 0 && aimIndependently != 0)
                    {
                        state.CurrentAngleRadians = parentAngle + rotationOffsetRadians;
                        state.DesiredAngleRadians = state.CurrentAngleRadians;
                    }

                    state.ParentPart = parentPart;
                    state.MountOffset = new float2(mount.MountOffset.x, mount.MountOffset.y);
                    state.RotationOffsetRadians = rotationOffsetRadians;
                    state.HasSeparateMount = hasSeparateMount;
                    state.AimIndependently = aimIndependently;
                    state.TurnSpeedRadiansPerSecond = math.radians(mount.TurnSpeed);

                    state.Damage = weapon.Damage;
                    state.TargetPriority = (int)weapon.TargetPriority;
                    state.RequireStationary = (byte)(weapon.RequireStationary ? 1 : 0);
                    state.MinRange = Mathf.Clamp(weapon.MinRange, 0f, Mathf.Max(0f, weapon.Range));
                    state.Range = weapon.Range;
                    state.ReloadTime = weapon.ReloadTime;
                    state.ProjectileSpeed = projectile.Speed;
                    state.ProjectileType = (int)projectile.Type;
                    state.MaxLifetime = projectile.MaxLifetime;
                    state.MaxTravelDistance = projectile.MaxTravelDistance;
                    state.SpreadAngleRadians = math.radians(projectile.SpreadAngleDegrees);
                    state.ExplosionRadius = projectile.ExplosionRadius;
                    state.FuseDelay = projectile.FuseDelay;
                    state.ImpactBehavior = projectile.ImpactBehavior;
                    state.HitRadius = projectile.HitRadius;
                    state.DetonateOnMiss = (byte)(projectile.DetonateOnMiss ? 1 : 0);

                    byte previousBurstMode = state.UseBurstFire;
                    state.UseBurstFire = (byte)(weapon.UseBurstFire ? 1 : 0);
                    state.BurstSizeMin = Mathf.Clamp(weapon.BurstSizeMin, 2, 10);
                    state.BurstSizeMax = Mathf.Clamp(weapon.BurstSizeMax, state.BurstSizeMin, 10);
                    state.BurstShotInterval = Mathf.Max(0.01f, weapon.BurstShotInterval);
                    state.BurstPauseMin = Mathf.Max(0f, weapon.BurstPauseMin);
                    state.BurstPauseMax = Mathf.Max(state.BurstPauseMin, weapon.BurstPauseMax);
                    state.ShortBurstPauseMaxFactor = Mathf.Clamp01(weapon.ShortBurstPauseMaxFactor);

                    if (previousBurstMode != state.UseBurstFire)
                    {
                        state.BurstShotsRemaining = 0;
                        state.BurstShotsTotal = 0;
                        state.CooldownRemaining = 0f;
                    }

                    if (stateIndex >= 0)
                        states[stateIndex] = state;
                    else
                        states.Add(state);
                }
            }

            // Если у модели пока нет назначенных установок, используем резервное оружие.
            // Это также позволяет менять комплект вооружения в Inspector без потери стрельбы.
            if (validSlotIds.Count == 0)
            {
                WeaponDefinition fallbackWeapon = unitDefinition.DefaultWeapon;
                if (fallbackWeapon == null && unitDefinition.WeaponAssignments != null)
                {
                    for (int i = 0; i < unitDefinition.WeaponAssignments.Length; i++)
                    {
                        UnitWeaponAssignment assignment = unitDefinition.WeaponAssignments[i];
                        if (assignment != null && assignment.Weapon != null)
                        {
                            fallbackWeapon = assignment.Weapon;
                            break;
                        }
                    }
                }

                if (fallbackWeapon != null && fallbackWeapon.ProjectileDefinition != null)
                {
                    int fallbackIndex = FindWeaponState(
                        states,
                        UnitWeaponStateFactory.DefinitionWeaponSlotId);

                    UnitWeaponState fallbackState = fallbackIndex >= 0
                        ? states[fallbackIndex]
                        : new UnitWeaponState
                        {
                            SlotId = UnitWeaponStateFactory.DefinitionWeaponSlotId,
                            ParentPart = UnitWeaponParentPart.Body,
                            CurrentAngleRadians = bodyAngle,
                            DesiredAngleRadians = bodyAngle,
                            Target = Entity.Null
                        };

                    ApplyWeaponDefinition(ref fallbackState, fallbackWeapon);

                    if (fallbackIndex >= 0)
                        states[fallbackIndex] = fallbackState;
                    else
                        states.Add(fallbackState);
                }
            }

            for (int i = states.Length - 1; i >= 0; i--)
            {
                int slotId = states[i].SlotId;
                bool keepFallback =
                    validSlotIds.Count == 0 &&
                    slotId == UnitWeaponStateFactory.DefinitionWeaponSlotId;

                if (!keepFallback && !validSlotIds.Contains(slotId))
                    states.RemoveAt(i);
            }

            firePoints.Clear();
            if (mounts == null)
                return;

            for (int i = 0; i < mounts.Length; i++)
            {
                UnitWeaponVisualDefinition mount = mounts[i];
                if (mount == null || string.IsNullOrWhiteSpace(mount.SlotId) ||
                    mount.FirePoints == null)
                    continue;

                int slotId = GetStableSlotId(mount.SlotId);
                if (!validSlotIds.Contains(slotId))
                    continue;

                for (int pointIndex = 0; pointIndex < mount.FirePoints.Length; pointIndex++)
                {
                    UnitWeaponFirePoint point = mount.FirePoints[pointIndex];
                    if (point == null)
                        continue;

                    string pointName = string.IsNullOrWhiteSpace(point.PointId)
                        ? "point_" + pointIndex
                        : point.PointId.Trim();

                    firePoints.Add(new UnitWeaponFirePointState
                    {
                        SlotId = slotId,
                        PointId = GetStableSlotId(pointName),
                        LocalPosition = new float2(point.LocalPosition.x, point.LocalPosition.y)
                    });
                }
            }
        }

        private void CollectInstances()
        {
            ClearInstanceLists(_bodyInstancesBySprite);
            ClearInstanceLists(_turretInstancesBySprite);
            ClearInstanceLists(_weaponInstancesBySprite);
            _diagnosticEntityCount = _diagnosticProfileCount = _diagnosticBodyCount = _diagnosticTurretCount = 0;
            _diagnosticWeaponDefinitions = _diagnosticWeaponSpritesAssigned = 0;
            _diagnosticWeaponStateBuffers = _diagnosticWeaponStates = 0;
            _diagnosticWeaponStateMatches = _diagnosticWeaponStateMisses = 0;
            _diagnosticWeaponsWithoutSprite = _diagnosticNullWeaponDefinitions = 0;

            using NativeArray<Entity> entities = _unitQuery.ToEntityArray(Allocator.Temp);
            _diagnosticEntityCount = entities.Length;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];

                int profileIndex = _entityManager.GetComponentData<UnitVisualProfileId>(entity).Value;
                if (profilesById == null || profileIndex < 0 || profileIndex >= profilesById.Length)
                    continue;

                UnitVehicleVisualProfile profile = profilesById[profileIndex];
                if (profile == null || !profile.HasBody) continue;
                _diagnosticProfileCount++;

                UnitMovementState movement = _entityManager.GetComponentData<UnitMovementState>(entity);
                Vector2 heading = new Vector2(movement.Heading.x, movement.Heading.y);
                heading = heading.sqrMagnitude <= 0.0001f ? Vector2.up : heading.normalized;

                UnitPosition position = _entityManager.GetComponentData<UnitPosition>(entity);
                float bodyAngle = GetSpriteRotationAngle(heading, profile.BodyRotationOffset);
                Sprite bodySprite = profile.BodySprite;

                Vector2 bodyPivot = new Vector2(
                    position.Value.x + profile.BodyPivotOffset.x,
                    position.Value.y + profile.BodyPivotOffset.y);
                Vector2 bodyCenter = bodyPivot +
                    Rotate(GetSpriteRectCenterOffset(bodySprite), bodyAngle) * visualScale;

                Matrix4x4 bodyMatrix = Matrix4x4.TRS(
                    new Vector3(bodyPivot.x, bodyPivot.y, DRAW_Z),
                    Quaternion.Euler(0f, 0f, bodyAngle),
                    Vector3.one * visualScale);

                if (!AddInstance(_bodyInstancesBySprite, bodySprite, bodyMatrix)) continue;
                _diagnosticBodyCount++;
                float turretAngle = GetSpriteRotationAngle(heading, profile.TurretRotationOffset);
                Vector2 turretPivot = bodyCenter;

                if (profile.HasTurret)
                {
                    if (_entityManager.HasComponent<UnitTurretState>(entity))
                    {
                        UnitTurretState turretState =
                            _entityManager.GetComponentData<UnitTurretState>(entity);

                        turretAngle = GetSpriteRotationAngle(
                            turretState.CurrentAngleRadians,
                            profile.TurretRotationOffset
                        );
                    }
                    else
                    {
                        // Резервный режим для сущностей старого архетипа.
                        turretAngle = GetLegacyTurretRotationAngle(
                            entity,
                            heading,
                            profile,
                            position.Value
                        );
                    }

                    turretPivot = bodyCenter +
                        Rotate(profile.BodyTurretMountOffset, bodyAngle) * visualScale;

                    Matrix4x4 turretMatrix = Matrix4x4.TRS(
                        new Vector3(turretPivot.x, turretPivot.y, DRAW_Z - 0.001f),
                        Quaternion.Euler(0f, 0f, turretAngle),
                        Vector3.one * visualScale);

                    if (AddInstance(_turretInstancesBySprite, profile.TurretSprite, turretMatrix))
                        _diagnosticTurretCount++;
                }

                CollectWeaponInstances(
                    entity, profile, bodyPivot, bodyAngle, turretPivot, turretAngle);
            }
        }

        private void CollectWeaponInstances(
            Entity entity,
            UnitVehicleVisualProfile profile,
            Vector2 bodyPivot,
            float bodyAngle,
            Vector2 turretPivot,
            float turretAngle)
        {
            UnitWeaponVisualDefinition[] weapons = profile.WeaponVisuals;
            if (weapons == null || weapons.Length == 0)
                return;

            _diagnosticWeaponDefinitions += weapons.Length;

            if (!_entityManager.HasBuffer<UnitWeaponState>(entity))
                return;

            _diagnosticWeaponStateBuffers++;
            DynamicBuffer<UnitWeaponState> weaponStates =
                _entityManager.GetBuffer<UnitWeaponState>(entity, true);
            _diagnosticWeaponStates += weaponStates.Length;

            for (int i = 0; i < weapons.Length; i++)
            {
                UnitWeaponVisualDefinition weapon = weapons[i];
                if (weapon == null)
                {
                    _diagnosticNullWeaponDefinitions++;
                    continue;
                }

                if (weapon.Sprite == null)
                {
                    _diagnosticWeaponsWithoutSprite++;
                    continue;
                }

                _diagnosticWeaponSpritesAssigned++;
                int slotId = GetStableSlotId(weapon.SlotId);
                int stateIndex = FindWeaponState(weaponStates, slotId);
                if (stateIndex >= 0) _diagnosticWeaponStateMatches++;
                else _diagnosticWeaponStateMisses++;

                Vector2 parentPivot = weapon.AttachToTurret ? turretPivot : bodyPivot;
                float parentAngle = weapon.AttachToTurret ? turretAngle : bodyAngle;

                Vector2 mountOffset = Vector2.zero;
                float spriteAngle = parentAngle + weapon.RotationOffset;

                if (stateIndex >= 0)
                {
                    UnitWeaponState weaponState = weaponStates[stateIndex];

                    if (weaponState.HasSeparateMount != 0)
                    {
                        mountOffset = new Vector2(
                            weaponState.MountOffset.x,
                            weaponState.MountOffset.y
                        );
                    }

                    // ECS хранит мировой угол от оси +X; спрайт ориентирован локальной осью +Y.
                    spriteAngle = math.degrees(weaponState.CurrentAngleRadians) - 90f;
                }

                // Если ECS-запись ещё не создана или профиль был обновлён после спавна,
                // сохраняем видимость спрайта и его привязку к родительской части.
                Vector2 weaponPivot = parentPivot +
                    Rotate(mountOffset, parentAngle) * visualScale;

                Matrix4x4 weaponMatrix = Matrix4x4.TRS(
                    new Vector3(weaponPivot.x, weaponPivot.y, DRAW_Z - 0.002f),
                    Quaternion.Euler(0f, 0f, spriteAngle),
                    Vector3.one * visualScale);

                AddInstance(_weaponInstancesBySprite, weapon.Sprite, weaponMatrix);
            }
        }

        private float GetLegacyTurretRotationAngle(
            Entity entity,
            Vector2 bodyHeading,
            UnitVehicleVisualProfile profile,
            float2 unitPosition)
        {
            float desiredAngle = GetSpriteRotationAngle(
                bodyHeading,
                profile.TurretRotationOffset
            );

            if (_entityManager.HasComponent<UnitCurrentTarget>(entity))
            {
                Entity target = _entityManager.GetComponentData<UnitCurrentTarget>(entity).Value;

                if (target != Entity.Null &&
                    _entityManager.Exists(target) &&
                    _entityManager.HasComponent<UnitPosition>(target))
                {
                    float2 targetPosition =
                        _entityManager.GetComponentData<UnitPosition>(target).Value;

                    Vector2 aim = new Vector2(
                        targetPosition.x - unitPosition.x,
                        targetPosition.y - unitPosition.y
                    );

                    if (aim.sqrMagnitude > 0.0001f)
                    {
                        desiredAngle = GetSpriteRotationAngle(
                            aim.normalized,
                            profile.TurretRotationOffset
                        );
                    }
                }
            }

            return desiredAngle;
        }

        private static void ApplyWeaponDefinition(
            ref UnitWeaponState state,
            WeaponDefinition weapon)
        {
            ProjectileDefinition projectile = weapon.ProjectileDefinition;
            if (projectile == null)
                return;

            state.Damage = weapon.Damage;
            state.TargetPriority = (int)weapon.TargetPriority;
            state.RequireStationary = (byte)(weapon.RequireStationary ? 1 : 0);
            state.MinRange = Mathf.Clamp(weapon.MinRange, 0f, Mathf.Max(0f, weapon.Range));
            state.Range = weapon.Range;
            state.ReloadTime = weapon.ReloadTime;
            state.ProjectileSpeed = projectile.Speed;
            state.ProjectileType = (int)projectile.Type;
            state.MaxLifetime = projectile.MaxLifetime;
            state.MaxTravelDistance = projectile.MaxTravelDistance;
            state.SpreadAngleRadians = math.radians(projectile.SpreadAngleDegrees);
            state.ExplosionRadius = projectile.ExplosionRadius;
            state.FuseDelay = projectile.FuseDelay;
            state.ImpactBehavior = projectile.ImpactBehavior;
            state.HitRadius = projectile.HitRadius;
            state.DetonateOnMiss = (byte)(projectile.DetonateOnMiss ? 1 : 0);

            byte previousBurstMode = state.UseBurstFire;
            state.UseBurstFire = (byte)(weapon.UseBurstFire ? 1 : 0);
            state.BurstSizeMin = Mathf.Clamp(weapon.BurstSizeMin, 2, 10);
            state.BurstSizeMax = Mathf.Clamp(weapon.BurstSizeMax, state.BurstSizeMin, 10);
            state.BurstShotInterval = Mathf.Max(0.01f, weapon.BurstShotInterval);
            state.BurstPauseMin = Mathf.Max(0f, weapon.BurstPauseMin);
            state.BurstPauseMax = Mathf.Max(state.BurstPauseMin, weapon.BurstPauseMax);
            state.ShortBurstPauseMaxFactor = Mathf.Clamp01(weapon.ShortBurstPauseMaxFactor);

            if (previousBurstMode != state.UseBurstFire)
            {
                state.BurstShotsRemaining = 0;
                state.BurstShotsTotal = 0;
                state.CooldownRemaining = 0f;
            }
        }

        private static int FindWeaponState(
            DynamicBuffer<UnitWeaponState> weaponStates,
            int slotId)
        {
            for (int i = 0; i < weaponStates.Length; i++)
            {
                if (weaponStates[i].SlotId == slotId)
                    return i;
            }

            return -1;
        }

        private static int GetStableSlotId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0;

            value = value.Trim();

            unchecked
            {
                uint hash = 2166136261;

                for (int i = 0; i < value.Length; i++)
                {
                    char character = char.ToLowerInvariant(value[i]);
                    hash ^= (byte)(character & 0xFF);
                    hash *= 16777619;
                    hash ^= (byte)(character >> 8);
                    hash *= 16777619;
                }

                int result = (int)(hash & 0x7FFFFFFF);
                return result == 0 ? 1 : result;
            }
        }

        private static float GetSpriteRotationAngle(Vector2 direction, float rotationOffset)
        {
            if (direction.sqrMagnitude <= 0.0001f) return rotationOffset;
            return -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg + rotationOffset;
        }

        private static float GetSpriteRotationAngle(
            float worldAngleRadians,
            float rotationOffsetDegrees)
        {
            return math.degrees(worldAngleRadians) - 90f + rotationOffsetDegrees;
        }

        private static Vector2 Rotate(Vector2 value, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            return new Vector2(value.x * cos - value.y * sin, value.x * sin + value.y * cos);
        }

        private static Vector2 GetSpriteRectCenterOffset(Sprite sprite)
        {
            if (sprite == null) return Vector2.zero;
            float ppu = Mathf.Max(0.0001f, sprite.pixelsPerUnit);
            Vector2 center = new Vector2(sprite.rect.width * 0.5f, sprite.rect.height * 0.5f);
            return (center - sprite.pivot) / ppu;
        }

        private static void ClearInstanceLists(Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            foreach (List<Matrix4x4> matrices in instances.Values) matrices.Clear();
        }

        private bool AddInstance(Dictionary<Sprite, List<Matrix4x4>> instances, Sprite sprite, Matrix4x4 matrix)
        {
            if (sprite == null) return false;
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
                    UnityEngine.Debug.LogWarning("Достигнут лимит экземпляров одного кадра спрайта. Часть техники не будет отображена.");
                }
                return false;
            }

            matrices.Add(matrix);
            return true;
        }

        private void DrawInstances()
        {
            DrawInstanceCollection(_bodyInstancesBySprite);
            DrawInstanceCollection(_turretInstancesBySprite);
            DrawInstanceCollection(_weaponInstancesBySprite);
        }

        private void DrawInstanceCollection(Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            foreach (KeyValuePair<Sprite, List<Matrix4x4>> pair in instances)
            {
                Sprite sprite = pair.Key;
                List<Matrix4x4> matrices = pair.Value;
                if (matrices.Count == 0) continue;

                Mesh mesh = GetSpriteMesh(sprite);
                Material material = GetSpriteMaterial(sprite);

                if (_diagnosticRenderInfo == "отрисовка ещё не проверена" && mesh != null && material != null)
                {
                    _diagnosticRenderInfo =
                        "шейдер=" + material.shader.name +
                        "; instancing=" + material.enableInstancing +
                        "; очередь=" + material.renderQueue +
                        "; текстура=" + sprite.texture.width + "x" + sprite.texture.height +
                        "; вершин=" + mesh.vertexCount +
                        "; границы Mesh=" + mesh.bounds +
                        "; границы Sprite=" + sprite.bounds;
                }

                if (mesh == null) { _diagnosticMeshFailures++; continue; }
                if (material == null) { _diagnosticMaterialFailures++; continue; }

                int offset = 0;
                while (offset < matrices.Count)
                {
                    int count = math.min(MAX_BATCH_SIZE, matrices.Count - offset);
                    for (int i = 0; i < count; i++) _batchMatrices[i] = matrices[offset + i];

                    Graphics.DrawMeshInstanced(
                        mesh, 0, material, _batchMatrices, count, null,
                        ShadowCastingMode.Off, false, gameObject.layer, null,
                        LightProbeUsage.Off, null);

                    _diagnosticDrawCalls++;
                    offset += count;
                }
            }
        }

        private void LogDiagnostics()
        {
            Camera camera = Camera.main;
            string cameraInfo = camera == null
                ? "камера Main не найдена"
                : "камера=" + camera.name +
                  ", слой рендерера видим=" + ((camera.cullingMask & (1 << gameObject.layer)) != 0);

            UnityEngine.Debug.Log(
                "[Диагностика техники] ECS-юнитов: " + _diagnosticEntityCount +
                "; юнитов с профилем: " + _diagnosticProfileCount +
                "; корпусов: " + CountInstances(_bodyInstancesBySprite) +
                "; башен: " + CountInstances(_turretInstancesBySprite) +
                "; отдельных спрайтов вооружения: " + CountInstances(_weaponInstancesBySprite) +
                "; записей WeaponVisuals: " + _diagnosticWeaponDefinitions +
                "; назначено спрайтов оружия: " + _diagnosticWeaponSpritesAssigned +
                "; установок без спрайта: " + _diagnosticWeaponsWithoutSprite +
                "; пустых записей оружия: " + _diagnosticNullWeaponDefinitions +
                "; юнитов с буфером WeaponState: " + _diagnosticWeaponStateBuffers +
                "; записей WeaponState: " + _diagnosticWeaponStates +
                "; совпадений SlotId: " + _diagnosticWeaponStateMatches +
                "; несовпадений SlotId: " + _diagnosticWeaponStateMisses +
                "; вызовов GPU-отрисовки: " + _diagnosticDrawCalls +
                "; ошибок Mesh: " + _diagnosticMeshFailures +
                "; ошибок Material: " + _diagnosticMaterialFailures +
                "; " + cameraInfo + "; рендер-данные: " + _diagnosticRenderInfo + ".");
        }

        private static int CountInstances(Dictionary<Sprite, List<Matrix4x4>> instances)
        {
            int count = 0;
            foreach (List<Matrix4x4> matrices in instances.Values) count += matrices.Count;
            return count;
        }

        private Mesh GetSpriteMesh(Sprite sprite)
        {
            if (_meshesBySprite.TryGetValue(sprite, out Mesh cached)) return cached;
            Vector2[] sourceVertices = sprite.vertices;
            Vector2[] sourceUvs = sprite.uv;
            ushort[] sourceTriangles = sprite.triangles;
            Vector3[] vertices = new Vector3[sourceVertices.Length];

            for (int i = 0; i < sourceVertices.Length; i++)
                vertices[i] = new Vector3(sourceVertices[i].x, sourceVertices[i].y, 0f);

            int[] triangles = new int[sourceTriangles.Length];
            for (int i = 0; i < sourceTriangles.Length; i++) triangles[i] = sourceTriangles[i];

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
            if (_materialsByTexture.TryGetValue(texture, out Material cached)) return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null || !shader.isSupported)
            {
                UnityEngine.Debug.LogError("Не найден или не поддерживается URP Unlit Shader для визуализации техники.");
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
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_Cull")) material.SetInt("_Cull", (int)CullMode.Off);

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
                if (mesh != null) Destroy(mesh);
            foreach (Material material in _materialsByTexture.Values)
                if (material != null) Destroy(material);

            _meshesBySprite.Clear();
            _materialsByTexture.Clear();
            _bodyInstancesBySprite.Clear();
            _turretInstancesBySprite.Clear();
            _weaponInstancesBySprite.Clear();
        }
    }
}