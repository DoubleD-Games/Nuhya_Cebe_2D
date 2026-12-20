using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Рассчитывает сближение с целью и маршрут поиска после потери контакта.
    /// </summary>
    [BurstCompile]
    public partial struct UnitFormationCombatMovementJob : IJobEntity
    {
        private const float MINIMUM_STANDOFF_DISTANCE = 0.5f;
        private const float STANDOFF_MARGIN = 0.25f;
        private const float ARRIVAL_DISTANCE = 0.5f;
        private const float DIRECTION_EPSILON_SQ = 0.0001f;
        private const float MINIMUM_SEARCH_RADIUS = 1.5f;
        private const float SEARCH_RADIUS_FACTOR = 0.5f;
        private const float MAX_SEARCH_DURATION = 18f;
        private const int SEARCH_WAYPOINT_COUNT = 8;

        [ReadOnly]
        public BufferLookup<UnitFormationMemberElement> MembersLookup;

        [ReadOnly]
        public ComponentLookup<UnitPosition> PositionLookup;

        [ReadOnly]
        public ComponentLookup<UnitHealth> HealthLookup;

        [ReadOnly]
        public ComponentLookup<UnitPlayerOrder> PlayerOrderLookup;

        [ReadOnly]
        public BufferLookup<UnitWeaponState> WeaponStatesLookup;

        [ReadOnly]
        public ComponentLookup<UnitDetectionRange> DetectionRangeLookup;

        public float DeltaTime;

        public void Execute(
            Entity groupEntity,
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState)
        {
            if (!MembersLookup.HasBuffer(groupEntity))
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            DynamicBuffer<UnitFormationMemberElement> members =
                MembersLookup[groupEntity];

            if (members.Length == 0)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            bool hasLiveContact =
                combatState.HasTarget != 0 &&
                combatState.Target != Entity.Null &&
                PositionLookup.HasComponent(combatState.Target) &&
                HealthLookup.HasComponent(combatState.Target) &&
                HealthLookup[combatState.Target].Current > 0f;

            if (group.TacticalMode != UnitFormationTacticalMode.Assault)
            {
                ApplyNonAssaultMode(
                    ref group,
                    ref combatState,
                    hasLiveContact,
                    hasLiveContact
                        ? PositionLookup[combatState.Target].Value
                        : float2.zero
                );

                return;
            }

            bool hasLastKnownPosition =
                combatState.HasLastKnownPosition != 0;

            if (!hasLiveContact && !hasLastKnownPosition)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            // При потере контакта используется только сохранённая позиция.
            // Актуальная позиция невидимого противника здесь не читается.
            float2 referencePosition = hasLiveContact
                ? PositionLookup[combatState.Target].Value
                : combatState.LastKnownPosition;

            float minimumWeaponRange = float.MaxValue;
            int rangedMemberCount = 0;
            int activeMemberCount = 0;
            bool allMembersAttack = true;

            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!PlayerOrderLookup.HasComponent(memberEntity) ||
                    !HealthLookup.HasComponent(memberEntity) ||
                    HealthLookup[memberEntity].Current <= 0f)
                {
                    continue;
                }

                activeMemberCount++;

                if (PlayerOrderLookup[memberEntity].OrderType !=
                    UnitPlayerOrderType.Attack)
                {
                    allMembersAttack = false;
                    break;
                }

                if (!WeaponStatesLookup.HasBuffer(memberEntity))
                    continue;

                DynamicBuffer<UnitWeaponState> memberWeapons =
                    WeaponStatesLookup[memberEntity];

                float memberMaximumRange = 0f;
                for (int weaponIndex = 0; weaponIndex < memberWeapons.Length; weaponIndex++)
                {
                    memberMaximumRange = math.max(
                        memberMaximumRange,
                        memberWeapons[weaponIndex].Range
                    );
                }

                if (memberMaximumRange <= 0f)
                    continue;

                minimumWeaponRange = math.min(
                    minimumWeaponRange,
                    memberMaximumRange
                );

                rangedMemberCount++;
            }

            if (!allMembersAttack ||
                activeMemberCount == 0 ||
                rangedMemberCount == 0)
            {
                ReturnToPlayerDestination(ref group, ref combatState);
                return;
            }

            float2 toReference =
                referencePosition - group.CurrentPosition;

            float2 forward = math.normalizesafe(
                toReference,
                group.Forward
            );

            if (math.lengthsq(forward) <= DIRECTION_EPSILON_SQ)
                forward = new float2(0f, 1f);

            group.Forward = forward;

            UnitFormationSlotUtility.CalculateDimensions(
                members.Length,
                group.FormationType,
                out _,
                out int rows
            );

            float rearwardExtent = 0f;
            float forwardExtent = 0f;
            float halfFormationDepth =
                math.max(0, rows - 1) * 0.5f *
                math.max(0f, group.Spacing);

            switch (group.FormationType)
            {
                case UnitFormationType.Column:
                    // Первый ряд колонны находится в центре, остальные позади.
                    rearwardExtent = math.max(0, rows - 1) *
                        math.max(0f, group.Spacing);
                    break;

                case UnitFormationType.Rectangle:
                    forwardExtent = halfFormationDepth;
                    rearwardExtent = halfFormationDepth;
                    break;
            }

            // Сохраняем безопасную дистанцию переднего ряда и учитываем дальность
            // оружия заднего ряда, насколько это позволяет геометрия построения.
            float desiredCenterDistance = math.max(
                forwardExtent + MINIMUM_STANDOFF_DISTANCE,
                minimumWeaponRange - rearwardExtent - STANDOFF_MARGIN
            );

            float2 stagingDestination =
                referencePosition - forward * desiredCenterDistance;

            if (hasLiveContact)
            {
                // Возобновление контакта сбрасывает прогресс поиска.
                ResetSearchProgress(ref combatState);
                combatState.TacticalDestination = stagingDestination;
            }
            else
            {
                UpdateSearch(
                    ref group,
                    ref combatState,
                    members,
                    stagingDestination
                );

                // Поиск мог завершиться в этом же обновлении.
                if (combatState.HasLastKnownPosition == 0)
                    return;
            }

            combatState.HasTacticalDestination = 1;

            float tacticalDistanceSq = math.distancesq(
                group.CurrentPosition,
                combatState.TacticalDestination
            );

            group.IsMoving = tacticalDistanceSq >
                ARRIVAL_DISTANCE * ARRIVAL_DISTANCE
                ? (byte)1
                : (byte)0;
        }

        private static void ApplyNonAssaultMode(
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState,
            bool hasLiveContact,
            float2 liveTargetPosition)
        {
            // Неагрессивные режимы не используют преследование и маршрут поиска.
            combatState.TacticalDestination = float2.zero;
            combatState.HasTacticalDestination = 0;
            combatState.SearchElapsed = 0f;
            combatState.SearchRadius = 0f;
            combatState.SearchWaypointIndex = 0;
            combatState.SearchDestination = float2.zero;
            combatState.IsSearching = 0;
            combatState.HasSearchDestination = 0;

            if (!hasLiveContact)
            {
                combatState.Target = Entity.Null;
                combatState.LastKnownTarget = Entity.Null;
                combatState.LastKnownPosition = float2.zero;
                combatState.HasTarget = 0;
                combatState.HasLastKnownPosition = 0;
            }

            // Оборона и удержание не перемещают центр группы.
            // Отход следует к точке, которую игрок задал обычным приказом.
            if (group.TacticalMode == UnitFormationTacticalMode.Withdraw)
            {
                float distanceSq = math.distancesq(
                    group.CurrentPosition,
                    group.Destination
                );

                group.IsMoving = distanceSq > ARRIVAL_DISTANCE * ARRIVAL_DISTANCE
                    ? (byte)1
                    : (byte)0;
            }
            else
            {
                group.IsMoving = 0;
            }

            // В обороне и при организованном отходе фронт может быть направлен
            // на видимую угрозу. При удержании направление остаётся неизменным.
            if (hasLiveContact &&
                group.TacticalMode != UnitFormationTacticalMode.HoldPosition)
            {
                float2 toTarget =
                    liveTargetPosition - group.CurrentPosition;

                if (math.lengthsq(toTarget) > DIRECTION_EPSILON_SQ)
                {
                    group.Forward = math.normalizesafe(
                        toTarget,
                        group.Forward
                    );
                }
            }
        }

        private void UpdateSearch(
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState,
            DynamicBuffer<UnitFormationMemberElement> members,
            float2 stagingDestination)
        {
            if (combatState.IsSearching == 0)
            {
                combatState.TacticalDestination = stagingDestination;

                float distanceToStagingSq = math.distancesq(
                    group.CurrentPosition,
                    stagingDestination
                );

                if (distanceToStagingSq >
                    ARRIVAL_DISTANCE * ARRIVAL_DISTANCE)
                {
                    return;
                }

                // Поиск начинается только после достижения позиции сближения.
                combatState.IsSearching = 1;
                combatState.SearchElapsed = 0f;
                combatState.SearchWaypointIndex = 0;
                combatState.SearchRadius = CalculateSearchRadius(members);
                combatState.SearchDestination =
                    combatState.LastKnownPosition +
                    GetSearchOffset(0) * combatState.SearchRadius;
                combatState.HasSearchDestination = 1;
            }

            combatState.SearchElapsed += math.max(0f, DeltaTime);

            if (combatState.SearchElapsed >= MAX_SEARCH_DURATION)
            {
                CompleteSearch(ref group, ref combatState);
                return;
            }

            if (combatState.HasSearchDestination == 0)
            {
                combatState.SearchDestination =
                    combatState.LastKnownPosition +
                    GetSearchOffset(combatState.SearchWaypointIndex) *
                    combatState.SearchRadius;

                combatState.HasSearchDestination = 1;
            }

            float distanceToWaypointSq = math.distancesq(
                group.CurrentPosition,
                combatState.SearchDestination
            );

            if (distanceToWaypointSq <=
                ARRIVAL_DISTANCE * ARRIVAL_DISTANCE)
            {
                combatState.SearchWaypointIndex++;

                if (combatState.SearchWaypointIndex >= SEARCH_WAYPOINT_COUNT)
                {
                    CompleteSearch(ref group, ref combatState);
                    return;
                }

                combatState.SearchDestination =
                    combatState.LastKnownPosition +
                    GetSearchOffset(combatState.SearchWaypointIndex) *
                    combatState.SearchRadius;
            }

            combatState.TacticalDestination =
                combatState.SearchDestination;
        }

        private float CalculateSearchRadius(
            DynamicBuffer<UnitFormationMemberElement> members)
        {
            float maximumDetectionRadius = 0f;

            for (int i = 0; i < members.Length; i++)
            {
                Entity memberEntity = members[i].Value;

                if (!HealthLookupIsAlive(memberEntity) ||
                    !DetectionRangeLookup.HasComponent(memberEntity))
                {
                    continue;
                }

                maximumDetectionRadius = math.max(
                    maximumDetectionRadius,
                    DetectionRangeLookup[memberEntity].Radius
                );
            }

            return math.max(
                MINIMUM_SEARCH_RADIUS,
                maximumDetectionRadius * SEARCH_RADIUS_FACTOR
            );
        }

        private bool HealthLookupIsAlive(Entity entity)
        {
            return HealthLookup.HasComponent(entity) &&
                   HealthLookup[entity].Current > 0f;
        }

        private static float2 GetSearchOffset(int waypointIndex)
        {
            const float diagonal = 0.70710678f;

            switch (waypointIndex)
            {
                case 0: return new float2(1f, 0f);
                case 1: return new float2(diagonal, diagonal);
                case 2: return new float2(0f, 1f);
                case 3: return new float2(-diagonal, diagonal);
                case 4: return new float2(-1f, 0f);
                case 5: return new float2(-diagonal, -diagonal);
                case 6: return new float2(0f, -1f);
                default: return new float2(diagonal, -diagonal);
            }
        }

        private static void ResetSearchProgress(
            ref UnitFormationCombatState combatState)
        {
            combatState.SearchElapsed = 0f;
            combatState.SearchRadius = 0f;
            combatState.SearchWaypointIndex = 0;
            combatState.SearchDestination = float2.zero;
            combatState.IsSearching = 0;
            combatState.HasSearchDestination = 0;
        }

        private static void CompleteSearch(
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState)
        {
            // После полного обхода формация забывает контакт и возвращается к приказу.
            combatState.LastKnownTarget = Entity.Null;
            combatState.LastKnownPosition = float2.zero;
            combatState.HasLastKnownPosition = 0;

            ResetSearchProgress(ref combatState);
            ReturnToPlayerDestination(ref group, ref combatState);
        }

        private static void ReturnToPlayerDestination(
            ref UnitFormationGroup group,
            ref UnitFormationCombatState combatState)
        {
            combatState.TacticalDestination = float2.zero;
            combatState.HasTacticalDestination = 0;

            ResetSearchProgress(ref combatState);

            float distanceSq = math.distancesq(
                group.CurrentPosition,
                group.Destination
            );

            group.IsMoving = distanceSq >
                ARRIVAL_DISTANCE * ARRIVAL_DISTANCE
                ? (byte)1
                : (byte)0;
        }
    }
}
