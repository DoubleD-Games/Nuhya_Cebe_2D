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
    }
}