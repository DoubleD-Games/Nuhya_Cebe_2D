using Unity.Mathematics;

namespace ModernWarfareRTS.Simulation.Units
{
    /// <summary>
    /// Детерминированно рассчитывает локальное и мировое положение слота формации.
    /// </summary>
    public static class UnitFormationSlotUtility
    {
        public static float2 CalculatePosition(
            in UnitFormationGroup group,
            int slotIndex)
        {
            if (slotIndex < 0)
                return group.Destination;

            int columns = group.FormationType switch
            {
                UnitFormationType.Line => math.max(1, group.Columns),
                UnitFormationType.Column => 1,
                _ => math.max(1, group.Columns)
            };

            int column = slotIndex % columns;
            int row = slotIndex / columns;

            float localX;
            float localY;

            if (group.FormationType == UnitFormationType.Line)
            {
                localX = (column - (columns - 1) * 0.5f) * group.Spacing;
                localY = 0f;
            }
            else if (group.FormationType == UnitFormationType.Column)
            {
                localX = 0f;
                localY = -row * group.Spacing;
            }
            else
            {
                int rows = math.max(1, (int)math.ceil(
                    (slotIndex + 1f) / columns
                ));

                int rowLength = columns;
                localX = (column - (rowLength - 1) * 0.5f) * group.Spacing;
                localY = ((rows - 1) * 0.5f - row) * group.Spacing;
            }

            float2 forward = math.normalizesafe(
                group.Forward,
                new float2(0f, 1f)
            );

            float2 right = new float2(forward.y, -forward.x);

            return group.Destination +
                right * localX +
                forward * localY;
        }
    }
}
