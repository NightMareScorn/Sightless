using System;
using System.IO;
using Sightless.Enemies;
using UnityEditor;
using UnityEngine;

namespace Sightless.EditorTools
{
    /// <summary>
    /// Editor-side sprite measuring (DEV-27): reads a sprite's sheet straight from its PNG (the imported texture is not
    /// readable) and hands the pixels to <see cref="SpriteTop"/>. Used by PrologueBuilder to store each enemy's head height,
    /// and by the tests that check the stored numbers.
    /// </summary>
    public static class SpriteMeasure
    {
        /// <summary>Height (u) of the top of the sprite's highest opaque pixel above its pivot.</summary>
        public static float OpaqueTop(Sprite sprite)
        {
            if (sprite == null) throw new ArgumentNullException(nameof(sprite));
            string path = AssetDatabase.GetAssetPath(sprite);
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!sheet.LoadImage(File.ReadAllBytes(path)))
                    throw new InvalidOperationException($"Cannot read {path}");
                if (sheet.width != sprite.texture.width || sheet.height != sprite.texture.height)
                    throw new InvalidOperationException($"{path} is imported at another size than the file.");
                return SpriteTop.OpaqueTop(sprite, sheet);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}
