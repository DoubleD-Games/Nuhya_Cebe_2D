using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Детерминированно рассчитывает положение слота формации.
    /// </summary>
    public static class UnitFormationSlotUtility
    {
        /// <summary>
        /// Рассчитывает размеры построения для заданного количества участников.
        /// </summary>
        public static void CalculateDimensions(
            int memberCount,
            UnitFormationType formationType,
            out int columns,
            out int rows)
        {
            int safeMemberCount = math.max(1, memberCount);

            switch (formationType)
            {
                case UnitFormationType.Line:
                    columns = safeMemberCount;
                    rows = 1;
                    break;

                case UnitFormationType.Column:
                    columns = 1;
                    rows = safeMemberCount;
                    break;

                default:
                    columns = math.max(
                        1,
                        (int)math.ceil(math.sqrt(safeMemberCount))
                    );

                    rows = (int)math.ceil(
                        (float)safeMemberCount / columns
                    );
                    break;
            }
        }

        /// <summary>
        /// Рассчитывает мировую позицию слота относительно текущего центра группы.
        /// </summary>
        public static float2 CalculatePosition(
            in UnitFormationGroup group,
            int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= group.MemberCount)
                return group.CurrentPosition;

            int columns = math.max(1, group.Columns);
            int rows = math.max(1, group.Rows);

            int column = slotIndex % columns;
            int row = slotIndex / columns;

            float localX;
            float localY;

            switch (group.FormationType)
            {
                case UnitFormationType.Line:
                    localX = (column - (group.MemberCount - 1) * 0.5f)
                        * group.Spacing;
                    localY = 0f;
                    break;

                case UnitFormationType.Column:
                    localX = 0f;
                    localY = -row * group.Spacing;
                    break;

                default:
                    int firstSlotInRow = row * columns;
                    int membersInRow = math.min(
                        columns,
                        group.MemberCount - firstSlotInRow
                    );

                    localX = (column - (membersInRow - 1) * 0.5f)
                        * group.Spacing;

                    localY = ((rows - 1) * 0.5f - row)
                        * group.Spacing;
                    break;
            }

            float2 forward = math.normalizesafe(
                group.Forward,
                new float2(0f, 1f)
            );

            float2 right = new float2(forward.y, -forward.x);

            return group.CurrentPosition +
                right * localX +
                forward * localY;
        }
    }
}
