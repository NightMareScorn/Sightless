using UnityEngine;

namespace Sightless.World
{
    /// <summary>
    /// Where a parallax layer stands for a camera position (ART-08), as pure functions. Scroll factors: 0 = still in the
    /// world, 1 = stuck to the camera.
    /// </summary>
    public static class ParallaxMath
    {
        /// <summary>Game pixels per unit: layers move in whole game pixels.</summary>
        public const float PIXELS_PER_UNIT = 32f;

        /// <summary>Rounds <paramref name="value"/> (u) to the game pixel grid (1/32 u).</summary>
        public static float Snap(float value) => Mathf.Floor(value * PIXELS_PER_UNIT + 0.5f) / PIXELS_PER_UNIT;

        /// <summary><paramref name="value"/> modulo <paramref name="width"/>, always in [0, width), negative values too.</summary>
        public static float WrapOffset(float value, float width)
        {
            if (width <= 0f) return 0f;
            float r = value - Mathf.Floor(value / width) * width;
            return r < 0f || r >= width ? 0f : r; // float rounding just outside the range
        }

        /// <summary>
        /// Centre x of a layer: it scrolls from <paramref name="originX"/> by <paramref name="scroll"/> × the camera's way,
        /// then moves by whole images of <paramref name="imageWidth"/> (the same picture) to within half an image of the
        /// camera. <paramref name="imageWidth"/> is a whole number of game pixels; 0 = the layer does not repeat.
        /// </summary>
        public static float LayerX(float cameraX, float originX, float scroll, float imageWidth)
        {
            float x = Snap(originX + (cameraX - originX) * scroll);
            if (imageWidth <= 0f) return x;
            float ahead = cameraX - x + imageWidth * 0.5f;
            return Snap(x + ahead - WrapOffset(ahead, imageWidth));
        }

        /// <summary>
        /// Bottom y of a layer: <paramref name="baseY"/> while the camera is at <paramref name="referenceY"/>, then
        /// <paramref name="scroll"/> × the camera's way from there. All in world u.
        /// </summary>
        public static float LayerY(float cameraY, float baseY, float referenceY, float scroll) =>
            Snap(baseY + (cameraY - referenceY) * scroll);

        /// <summary>
        /// Width (u) to draw a repeated image: whole images, enough for <paramref name="viewWidth"/> plus one image on each side.
        /// </summary>
        public static float TiledWidth(float viewWidth, float imageWidth) =>
            Mathf.Ceil((viewWidth + 2f * imageWidth) / imageWidth) * imageWidth;
    }
}
