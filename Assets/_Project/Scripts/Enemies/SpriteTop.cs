using UnityEngine;

namespace Sightless.Enemies
{
    /// <summary>
    /// Measures how high a sprite's drawing reaches above its pivot (DEV-27): the top edge of its highest pixel that is not
    /// transparent, in world units. PrologueBuilder measures each enemy's first idle frame with it and stores the result as
    /// that enemy's head height (<see cref="EnemyTellGlint"/>), so the glint sits just above the head, not above a guessed
    /// body height. Pure: works on a pixel array, so EditMode tests can feed it any picture.
    /// </summary>
    public static class SpriteTop
    {
        /// <summary>
        /// Height (u) of the top edge of the highest opaque pixel of <paramref name="rect"/>, above the pivot.
        /// <paramref name="pixels"/> is the whole texture, row by row from the bottom (Unity's order, as
        /// <see cref="Texture2D.GetPixels32()"/> gives it), <paramref name="textureWidth"/> wide. A pixel counts when its alpha
        /// is above <paramref name="alphaThreshold"/>. Returns 0 when the rect is empty.
        /// </summary>
        public static float OpaqueTop(Color32[] pixels, int textureWidth, RectInt rect, float pivotYPixels,
            float pixelsPerUnit, byte alphaThreshold = 0)
        {
            for (int y = rect.yMax - 1; y >= rect.yMin; y--)
            {
                int row = y * textureWidth;
                for (int x = rect.xMin; x < rect.xMax; x++)
                {
                    if (pixels[row + x].a > alphaThreshold)
                        return (y + 1 - rect.yMin - pivotYPixels) / pixelsPerUnit;
                }
            }
            return 0f;
        }

        /// <summary>
        /// <see cref="OpaqueTop(Color32[], int, RectInt, float, float, byte)"/> for a sprite whose sheet has been read into
        /// <paramref name="sheet"/> (any readable copy of the sprite's texture, same size).
        /// </summary>
        public static float OpaqueTop(Sprite sprite, Texture2D sheet, byte alphaThreshold = 0)
        {
            Rect r = sprite.rect;
            var rect = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width),
                Mathf.RoundToInt(r.height));
            return OpaqueTop(sheet.GetPixels32(), sheet.width, rect, sprite.pivot.y, sprite.pixelsPerUnit, alphaThreshold);
        }
    }
}
