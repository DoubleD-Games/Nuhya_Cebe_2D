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
            if (frameCount <= 1)
                return localOffset;

            frameIndex = (frameIndex % frameCount + frameCount) % frameCount;

            if (frameIndex == 0)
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

        /// <summary>
        /// Возвращает смещение геометрического центра прямоугольника спрайта
        /// относительно его фактического Unity Sprite Pivot.
        /// В отличие от Sprite.bounds.center, не зависит от режима Tight Mesh.
        /// </summary>
        public static Vector2 GetSpriteRectCenterOffset(Sprite sprite)
        {
            if (sprite == null)
                return Vector2.zero;

            float pixelsPerUnit = Mathf.Max(0.0001f, sprite.pixelsPerUnit);

            Vector2 rectCenter = new Vector2(
                sprite.rect.width * 0.5f,
                sprite.rect.height * 0.5f
            );

            return (rectCenter - sprite.pivot) / pixelsPerUnit;
        }

    }
}