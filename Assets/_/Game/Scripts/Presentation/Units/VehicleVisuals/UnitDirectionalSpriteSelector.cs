using UnityEngine;

namespace ModernWarfareRTS.Presentation.Units
{
    /// <summary>
    /// Выбирает ближайший направленный спрайт по мировому вектору.
    /// Не предполагает фиксированное количество направлений.
    /// </summary>
    public static class UnitDirectionalSpriteSelector
    {
        public static int GetFrameIndex(
            Vector2 direction,
            int frameCount,
            float frameZeroAngle,
            bool clockwise)
        {
            if (frameCount <= 1 || direction.sqrMagnitude <= 0.000001f)
                return 0;

            float directionAngle =
                Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;

            float relativeAngle =
                Mathf.DeltaAngle(frameZeroAngle, directionAngle);

            if (!clockwise)
                relativeAngle = -relativeAngle;

            float frameStep = 360f / frameCount;
            int frameIndex = Mathf.RoundToInt(relativeAngle / frameStep);

            return (frameIndex % frameCount + frameCount) % frameCount;
        }

        public static Sprite GetSprite(
            Sprite[] frames,
            Vector2 direction,
            float frameZeroAngle,
            bool clockwise)
        {
            if (frames == null || frames.Length == 0)
                return null;

            int frameIndex = GetFrameIndex(
                direction,
                frames.Length,
                frameZeroAngle,
                clockwise
            );

            return frames[frameIndex];
        }

        /// <summary>
        /// Поворачивает локальную точку кадра 0 на угол выбранного кадра.
        /// Спрайты с направлениями по часовой стрелке поворачивают локальную точку
        /// по часовой стрелке в плоскости Unity XY.
        /// </summary>
        public static Vector2 RotateOffsetForFrame(
            Vector2 localOffset,
            int frameIndex,
            int frameCount,
            bool clockwise)
        {
            if (frameCount <= 1 || frameIndex == 0)
                return localOffset;

            float frameStep = 360f / frameCount;
            float angle = frameStep * frameIndex;

            if (clockwise)
                angle = -angle;

            float radians = angle * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);

            return new Vector2(
                localOffset.x * cos - localOffset.y * sin,
                localOffset.x * sin + localOffset.y * cos
            );
        }
    }
}