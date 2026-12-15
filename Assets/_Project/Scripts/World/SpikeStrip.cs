using UnityEngine;

namespace Sightless.World
{
    /// <summary>The sizes of a strip of spikes <see cref="Tiles"/> tiles long (1 tile = 1 u), as a pure function.</summary>
    public readonly struct SpikeStripLayout
    {
        /// <summary>Height of the hurting zone (u), standing on the floor.</summary>
        public const float ZONE_HEIGHT = 0.5f;
        /// <summary>Height of the drawn spikes (u): one tile.</summary>
        public const float SPRITE_HEIGHT = 1f;

        /// <summary>Tiles long (at least 1).</summary>
        public readonly int Tiles;

        /// <summary>The layout of a strip <paramref name="tiles"/> long.</summary>
        public SpikeStripLayout(int tiles) => Tiles = Mathf.Max(1, tiles);

        /// <summary>The <see cref="HazardZone"/> size: tiles × 0.5 u.</summary>
        public Vector2 ZoneSize => new Vector2(Tiles, ZONE_HEIGHT);
        /// <summary>The zone centre above the strip's bottom centre.</summary>
        public Vector2 ZoneOffset => new Vector2(0f, ZONE_HEIGHT * 0.5f);
        /// <summary>The tiled sprite size: tiles × 1 u.</summary>
        public Vector2 SpriteSize => new Vector2(Tiles, SPRITE_HEIGHT);
        /// <summary>The sprite centre above the strip's bottom centre.</summary>
        public Vector2 SpriteOffset => new Vector2(0f, SPRITE_HEIGHT * 0.5f);
    }

    /// <summary>
    /// A strip of spikes (DEV-14 spec E; GDD 2.6): place it with this object at the bottom centre of the strip, on the floor,
    /// and set <see cref="Tiles"/>. It sizes its <see cref="HazardZone"/> (Spikes, tiles × 0.5 u) and draws the spike tile
    /// repeated (SpriteRenderer Tiled, placeholder tile_spikes_ph until ART-08). No solid collider: the rules of DEV-08
    /// (−20, back to SafeGround) apply. Prefab: Prefabs/World/Hazard_Spikes.prefab; place it under a <see cref="Room"/>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class SpikeStrip : MonoBehaviour
    {
        [Tooltip("Tiles long (1 tile = 1 u).")]
        [SerializeField, Min(1)] private int tiles = 4;
        [SerializeField] private HazardZone zone;
        [SerializeField] private SpriteRenderer sprite;

        /// <summary>Tiles long.</summary>
        public int Tiles => tiles;
        /// <summary>The hurting zone.</summary>
        public HazardZone Zone => zone;
        /// <summary>The drawn spikes.</summary>
        public SpriteRenderer Sprite => sprite;

        /// <summary>Sets the parts (builders).</summary>
        public void SetParts(HazardZone hazard, SpriteRenderer renderer)
        {
            zone = hazard;
            sprite = renderer;
            Apply();
        }

        /// <summary>Sets the length in tiles and resizes the zone and the sprite.</summary>
        public void SetTiles(int value)
        {
            tiles = Mathf.Max(1, value);
            Apply();
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            // A SpriteRenderer may not be resized inside OnValidate (it sends a message): do it right after.
            if (!Matches()) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
#endif
        }

        /// <summary>True when the zone and the sprite already have the sizes of <see cref="Tiles"/>.</summary>
        public bool Matches()
        {
            var layout = new SpikeStripLayout(tiles);
            return (zone == null || zone.Size == layout.ZoneSize && zone.Kind == HazardKind.Spikes
                       && (Vector2)zone.transform.localPosition == layout.ZoneOffset)
                   && (sprite == null || sprite.drawMode == SpriteDrawMode.Tiled && sprite.size == layout.SpriteSize
                       && (Vector2)sprite.transform.localPosition == layout.SpriteOffset);
        }

        /// <summary>Resizes the zone and the sprite to <see cref="Tiles"/>.</summary>
        public void Apply()
        {
            var layout = new SpikeStripLayout(tiles);
            if (zone != null)
            {
                zone.Configure(HazardKind.Spikes, layout.ZoneSize);
                zone.transform.localPosition = layout.ZoneOffset;
            }
            if (sprite != null)
            {
                sprite.drawMode = SpriteDrawMode.Tiled;
                sprite.size = layout.SpriteSize;
                sprite.transform.localPosition = layout.SpriteOffset;
            }
        }
    }
}
